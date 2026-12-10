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
        objectType = typeof(Object);   // 칼날 정의 또는 Sword/Blade 폴더의 glb 모델
        allowSceneObjects = false;
        tooltip = "칼날 PartDefinition 또는 Art/Models/Sword/Blade의 glb 모델을 넣으세요 (정의가 없으면 자동 생성).";
        style.width = 170;
        var anchor = BladeEditorActions.FindAnchor();
        if (BladeEditorOverlay.Selected == null && anchor && anchor.Placement) BladeEditorOverlay.Selected = anchor.Placement.StartPart;
        SetValueWithoutNotify(BladeEditorOverlay.Selected);
        this.RegisterValueChangedCallback(e =>
        {
            if (e.newValue == null) { BladeEditorOverlay.Selected = null; return; }
            var blade = BladeEditorActions.ResolveBlade(e.newValue);
            if (blade == null)
            {
                Debug.LogWarning($"[블레이드 에디터] {e.newValue.name}은(는) 칼날이 아닙니다 (칼날 정의 또는 Sword/Blade 폴더의 모델만).");
                SetValueWithoutNotify(e.previousValue);
                return;
            }
            BladeEditorOverlay.Selected = blade;
            SetValueWithoutNotify(blade);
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
