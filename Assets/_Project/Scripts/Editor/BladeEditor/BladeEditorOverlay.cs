using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.Toolbars;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Scene 뷰 툴바의 블레이드 에디터: 칼날 칸 + 불러오기 + 저장 (VFX 버튼과 같은 오버레이 방식).</summary>
[Overlay(typeof(SceneView), "endlessblade-blade-editor", "블레이드 에디터", true)]
public class BladeEditorOverlay : ToolbarOverlay
{
    public BladeEditorOverlay() : base(BladeEditorField.Id, BladeEditorLoadButton.Id, BladeEditorSaveButton.Id) { }

    /// <summary>칸에서 고른 칼날 (버튼들이 공유).</summary>
    public static PartDefinition Selected;
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class BladeEditorField : ObjectField
{
    public const string Id = "EndlessBlade/BladeEditorField";

    public BladeEditorField()
    {
        objectType = typeof(PartDefinition);
        allowSceneObjects = false;
        tooltip = "칼날(slot=Blade) PartDefinition만 넣을 수 있습니다.";
        style.width = 170;
        var anchor = BladeEditorActions.FindAnchor();
        if (BladeEditorOverlay.Selected == null && anchor && anchor.Placement) BladeEditorOverlay.Selected = anchor.Placement.StartPart;
        SetValueWithoutNotify(BladeEditorOverlay.Selected);
        this.RegisterValueChangedCallback(e =>
        {
            if (e.newValue is PartDefinition p && p.slot != PartSlot.Blade)
            {
                Debug.LogWarning($"[블레이드 에디터] {p.name}은(는) 칼날이 아닙니다.");
                SetValueWithoutNotify(e.previousValue);
                return;
            }
            BladeEditorOverlay.Selected = e.newValue as PartDefinition;
        });
    }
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
        tooltip = "현재 파츠 위치를 이 칼날의 부착 위치(BladeFit)로 저장합니다.";
        clicked += BladeEditorActions.Save;
    }
}
