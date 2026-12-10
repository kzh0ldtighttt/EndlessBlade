using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.Toolbars;

/// <summary>Scene 뷰 안의 작은 "VFX" 버튼: VFX 미리보기 창을 열거나, 최소화돼 있으면 되살린다.</summary>
[Overlay(typeof(SceneView), "endlessblade-vfx-preview", "VFX 미리보기", true)]
public class VfxPreviewSceneOverlay : ToolbarOverlay
{
    public VfxPreviewSceneOverlay() : base(VfxPreviewSceneButton.Id) { }
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class VfxPreviewSceneButton : EditorToolbarButton
{
    public const string Id = "EndlessBlade/VfxPreviewSceneButton";

    public VfxPreviewSceneButton()
    {
        text = "VFX";
        tooltip = "VFX 미리보기 창 열기";
        clicked += VfxPreviewWindow.OpenOrRestore;
    }
}
