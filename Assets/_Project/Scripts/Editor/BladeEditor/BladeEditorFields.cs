using UnityEditor;
using UnityEditor.Toolbars;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>블레이드 에디터 툴바의 파츠 칸 공통: 정의 또는 해당 종류 폴더의 glb만 받는다.</summary>
public abstract class BladePartField : ObjectField
{
    readonly PartSlot _slot;

    protected BladePartField(PartSlot slot, string tip)
    {
        _slot = slot;
        objectType = typeof(Object);   // 정의 또는 Art/Models/Sword/<종류>의 glb
        allowSceneObjects = false;
        tooltip = tip;
        style.width = 150;
        SetValueWithoutNotify(Current());
        this.RegisterValueChangedCallback(e =>
        {
            if (e.newValue == null) { SetValueWithoutNotify(e.previousValue); return; }
            var def = BladePartResolver.Resolve(e.newValue, _slot);
            if (def == null)
            {
                Debug.LogWarning($"[블레이드 에디터] {e.newValue.name}은(는) {_slot} 파츠가 아닙니다 ({_slot} 정의 또는 Sword/{_slot} 폴더의 모델만).");
                SetValueWithoutNotify(e.previousValue);
                return;
            }
            SetValueWithoutNotify(def);
            Picked(def);
        });
    }

    protected abstract PartDefinition Current();
    protected abstract void Picked(PartDefinition def);
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class BladeEditorField : BladePartField
{
    public const string Id = "EndlessBlade/BladeEditorField";
    public BladeEditorField() : base(PartSlot.Blade, "칼날: 정의 또는 Art/Models/Sword/Blade의 glb (정의가 없으면 자동 생성). 불러오기를 눌러 씬에 적용.") { }

    protected override PartDefinition Current()
    {
        if (BladeEditorOverlay.Selected == null)
        {
            var anchor = BladeEditorActions.FindAnchor();
            if (anchor && anchor.Placement) BladeEditorOverlay.Selected = anchor.Placement.StartPart;
        }
        return BladeEditorOverlay.Selected;
    }

    protected override void Picked(PartDefinition def) => BladeEditorOverlay.Selected = def;
}

/// <summary>가드·핸들 칸: 고르는 즉시 씬 미리보기에서 교체(인벤토리·플레이 영향 없음).</summary>
public abstract class SwapPartField : BladePartField
{
    readonly PartSlot _slot;
    protected SwapPartField(PartSlot slot, string tip) : base(slot, tip) { _slot = slot; }

    protected override PartDefinition Current()
    {
        var anchor = BladeEditorActions.FindAnchor();
        return anchor ? anchor.PreviewPart(_slot) : null;
    }

    protected override void Picked(PartDefinition def) => BladeEditorActions.Swap(def);
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class GuardEditorField : SwapPartField
{
    public const string Id = "EndlessBlade/GuardEditorField";
    public GuardEditorField() : base(PartSlot.Guard, "가드: 넣으면 미리보기에서 바로 교체. 보석 위치는 옆의 가드 저장으로 이 가드에 저장.") { }
}

[EditorToolbarElement(Id, typeof(SceneView))]
public class HandleEditorField : SwapPartField
{
    public const string Id = "EndlessBlade/HandleEditorField";
    public HandleEditorField() : base(PartSlot.Handle, "핸들: 넣으면 미리보기에서 바로 교체.") { }
}
