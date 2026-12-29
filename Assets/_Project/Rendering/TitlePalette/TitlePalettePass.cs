using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

/// <summary>화면에 마지막으로 그리는 카메라에서 3D와 Overlay UI를 합친 그림에 팔레트·디더링을 한 번 입힌다(모든 씬 공통, 새로 만드는 Canvas도 자동 포함).
/// Overlay UI는 원래 URP가 최종 화면에 직접 그리므로, 여기서 먼저 그리고 URP가 또 그리지 않게 한다. 텍스처에 그리는 카메라(감상·초상화·썸네일)에는 입히지 않는다: 그 그림이 UI로 화면에 오를 때 함께 받는다.</summary>
internal sealed class TitlePalettePass : ScriptableRenderPass
{
    class UiData { public RendererListHandle list; public TextureHandle target; }

    static TitlePalettePass pass;
    static Camera screen;   // 이번 렌더링에서 화면에 마지막으로 그리는 Base 카메라(없으면 null)
    readonly Material material;
    readonly Texture3D palette;
    readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();

    TitlePalettePass()
    {
        renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        requiresIntermediateTexture = true;
        var data = Resources.Load<TextAsset>("EndlessBladeTitleLut");
        palette = new Texture3D(64, 64, 64, GraphicsFormat.R8G8B8A8_UNorm, TextureCreationFlags.None)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        palette.SetPixelData(data.bytes, 0);
        palette.Apply(false, true);
        material = GameSettings.RetroMaterial;   // TitleRetroSettings의 런타임 복사본(환경설정 값 반영)
        properties.SetTexture("_Palette", palette);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        Uninstall();
        RenderPipelineManager.beginContextRendering += FindScreen;
        RenderPipelineManager.beginCameraRendering += Enqueue;
        RenderPipelineManager.endContextRendering += GiveBackUi;
        Application.quitting += Uninstall;
    }

    static void Uninstall()
    {
        RenderPipelineManager.beginContextRendering -= FindScreen;
        RenderPipelineManager.beginCameraRendering -= Enqueue;
        RenderPipelineManager.endContextRendering -= GiveBackUi;
        Application.quitting -= Uninstall;
        if (pass == null) return;
        CoreUtils.Destroy(pass.palette);
        pass = null;
    }

    static void FindScreen(ScriptableRenderContext context, List<Camera> cameras)
    {
        screen = null;
        foreach (var c in cameras)
            if (c.cameraType == CameraType.Game && !c.targetTexture && (!screen || c.depth >= screen.depth)
                && c.TryGetComponent<UniversalAdditionalCameraData>(out var data) && data.renderType == CameraRenderType.Base) screen = c;
    }

    static void Enqueue(ScriptableRenderContext context, Camera camera)
    {
        if (!screen || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data)) return;
        if (camera != screen && !(data.renderType == CameraRenderType.Overlay && screen.GetUniversalAdditionalCameraData().cameraStack.Contains(camera))) return;
        pass ??= new TitlePalettePass();
        data.scriptableRenderer.EnqueuePass(pass);
    }

    static void GiveBackUi(ScriptableRenderContext context, List<Camera> cameras)
    {
        if (screen) SupportedRenderingFeatures.active.rendersUIOverlay = true;
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
    {
        var cameraData = frameData.Get<UniversalCameraData>();
        if (!cameraData.resolveFinalTarget) return;   // 카메라 스택은 마지막 카메라에서만
        var resources = frameData.Get<UniversalResourceData>();
        var source = resources.activeColorTexture;
        var desc = graph.GetTextureDesc(source);
        desc.clearBuffer = false;
        desc.name = "Title Palette Color";
        var result = graph.CreateTexture(desc);

        // 화면과 같은 형식(0~1로 잘림)에 옮긴 뒤 UI를 얹음: 1보다 밝은 불꽃 위의 반투명 창·페이드가 지금과 같게 섞이도록
        desc.name = "Screen With UI";
        desc.format = GraphicsFormat.R8G8B8A8_SRGB;
        desc.msaaSamples = MSAASamples.None;
        desc.bindTextureMS = false;
        var composed = graph.CreateTexture(desc);
        graph.AddBlitPass(source, composed, Vector2.one, Vector2.zero, passName: "Copy Screen");
        DrawUi(graph, cameraData.camera, composed, desc);

        var blit = new RenderGraphUtils.BlitMaterialParameters(composed, result, material, 0) { propertyBlock = properties };
        graph.AddBlitPass(blit, passName: "Title Palette Color");
        resources.cameraColor = result;
    }

    /// <summary>URP의 DrawScreenSpaceUIPass와 같은 순서로 Overlay UI를 그린다(uGUI는 마스크용 스텐실이 필요, IMGUI·소프트웨어 커서는 따로).</summary>
    static void DrawUi(RenderGraph graph, Camera camera, TextureHandle target, TextureDesc desc)
    {
        desc.name = "Screen UI Depth";
        desc.format = CoreUtils.GetDefaultDepthStencilFormat();
        desc.clearBuffer = true;
        var depth = graph.CreateTexture(desc);
        using (var builder = graph.AddRasterRenderPass<UiData>("Screen UI", out var data))
        {
            builder.UseAllGlobalTextures(true);
            builder.SetRenderAttachment(target, 0, AccessFlags.ReadWrite);
            builder.SetRenderAttachmentDepth(depth, AccessFlags.ReadWrite);
            data.list = graph.CreateUIOverlayRendererList(camera, UISubset.UIToolkit_UGUI);
            builder.UseRendererList(data.list);
            builder.SetRenderFunc(static (UiData d, RasterGraphContext c) =>
            {
                SupportedRenderingFeatures.active.rendersUIOverlay = true;   // 기록이 끝나 URP가 건너뛴 뒤: 엔진이 렌더링 뒤에 UI를 또 그리지 않게 되돌림
                c.cmd.DrawRendererList(d.list);
            });
        }
        using (var builder = graph.AddUnsafePass<UiData>("Screen IMGUI", out var data))
        {
            data.target = target;
            builder.UseTexture(target, AccessFlags.ReadWrite);
            data.list = graph.CreateUIOverlayRendererList(camera, UISubset.LowLevel);
            builder.UseRendererList(data.list);
            builder.SetRenderFunc(static (UiData d, UnsafeGraphContext c) =>
            {
                c.cmd.SetRenderTarget(d.target);
                c.cmd.DrawRendererList(d.list);
            });
        }
        SupportedRenderingFeatures.active.rendersUIOverlay = false;   // 이 카메라의 기록이 끝날 때까지: URP가 최종 화면에 UI를 또 그리지 않게
    }
}
