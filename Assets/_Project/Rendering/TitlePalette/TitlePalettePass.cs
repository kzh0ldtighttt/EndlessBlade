using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;

internal sealed class TitlePalettePass : ScriptableRenderPass
{
    const string TitleScene = "Assets/_Project/Scenes/TitleScene.unity";
    static TitlePalettePass pass;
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
        material = Resources.Load<Material>("TitleRetroSettings");
        properties.SetTexture("_Palette", palette);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        Uninstall();
        RenderPipelineManager.beginCameraRendering += Enqueue;
        Application.quitting += Uninstall;
    }

    static void Uninstall()
    {
        RenderPipelineManager.beginCameraRendering -= Enqueue;
        Application.quitting -= Uninstall;
        if (pass == null) return;
        CoreUtils.Destroy(pass.palette);
        pass = null;
    }

    static void Enqueue(ScriptableRenderContext context, Camera camera)
    {
        if (camera.cameraType != CameraType.Game || camera.gameObject.scene.path != TitleScene ||
            !camera.CompareTag("MainCamera") || !camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData)) return;
        pass ??= new TitlePalettePass();
        cameraData.scriptableRenderer.EnqueuePass(pass);
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
    {
        var resources = frameData.Get<UniversalResourceData>();
        var source = resources.activeColorTexture;
        var desc = graph.GetTextureDesc(source);
        desc.name = "Title Palette Color";
        desc.clearBuffer = false;
        var result = graph.CreateTexture(desc);
        var blit = new RenderGraphUtils.BlitMaterialParameters(source, result, material, 0) { propertyBlock = properties };
        graph.AddBlitPass(blit, passName: desc.name);
        resources.cameraColor = result;
    }
}
