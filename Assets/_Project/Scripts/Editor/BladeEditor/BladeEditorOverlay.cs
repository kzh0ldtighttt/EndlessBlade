using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.Toolbars;

/// <summary>
/// Scene 뷰 툴바의 블레이드 에디터: [칼날 칸][불러오기][저장] [가드 칸][가드 저장] [핸들 칸] (VFX 버튼과 같은 오버레이 방식).
/// </summary>
[Overlay(typeof(SceneView), "endlessblade-blade-editor", "블레이드 에디터", true)]
public class BladeEditorOverlay : ToolbarOverlay
{
    public BladeEditorOverlay() : base(
        BladeEditorField.Id, BladeEditorLoadButton.Id, BladeEditorSaveButton.Id,
        GuardEditorField.Id, GuardEditorSaveButton.Id,
        HandleEditorField.Id) { }

    /// <summary>칼날 칸에서 고른 칼날 (불러오기 버튼이 사용).</summary>
    public static PartDefinition Selected;
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class BladeEditorLoadButton : EditorToolbarButton
{
    public const string Id = "EndlessBlade/BladeEditorLoadButton";

    public BladeEditorLoadButton()
    {
        text = "불러오기";
        tooltip = "씬의 칼날을 고른 칼날로 교체하고, 가드·핸들·보석 위치를 인스펙터에서 수정할 수 있게 합니다.";
        clicked += () => BladeEditorActions.Load(BladeEditorOverlay.Selected);
    }
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class BladeEditorSaveButton : EditorToolbarButton
{
    public const string Id = "EndlessBlade/BladeEditorSaveButton";

    public BladeEditorSaveButton()
    {
        text = "저장";
        tooltip = "가드·핸들 위치를 이 칼날의 부착 위치(BladeFit)로 저장하고, 보석 위치도 가드에 저장합니다.";
        clicked += BladeEditorActions.Save;
    }
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class GuardEditorSaveButton : EditorToolbarButton
{
    public const string Id = "EndlessBlade/GuardEditorSaveButton";

    public GuardEditorSaveButton()
    {
        text = "가드 저장";
        tooltip = "보석 위치를 현재 가드 정의에 저장합니다 (모든 칼날 공용).";
        clicked += () => BladeEditorActions.SaveGuard(true);
    }
}
