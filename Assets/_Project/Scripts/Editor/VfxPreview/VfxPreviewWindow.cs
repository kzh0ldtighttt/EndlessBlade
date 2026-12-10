using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// VFX 미리보기 창(에디터 전용). 왼쪽 = 네 패키지 폴더별 프리팹 목록, 오른쪽 = 선택한 효과의 3D 미리보기와 다시 재생.
/// 일반 EditorWindow라 탭 도킹·별도 창 분리가 된다. 작업 씬·Play 모드와 무관하게 동작한다.
/// </summary>
public class VfxPreviewWindow : EditorWindow
{
    const float ListWidth = 300f, FrameInterval = 1f / 30f;

    List<VfxPack> _packs;
    VfxEntry _sel;
    VfxPreviewStage _stage;
    Vector2 _scroll;
    double _last, _lastPaint;
    GUIStyle _item, _itemSel;

    [MenuItem("EndlessBlade/VFX 미리보기")]
    static void Open() => GetWindow<VfxPreviewWindow>("VFX 미리보기").Show();

    void OnEnable()
    {
        _packs = VfxCatalog.Load();
        _stage = new VfxPreviewStage();
        _last = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        if (_sel != null) _stage.Load(_sel);
    }

    void OnDisable()
    {
        EditorApplication.update -= Tick;
        _stage?.Dispose(); _stage = null;
    }

    public void Select(VfxEntry e) { _sel = e; _stage.Load(e); Repaint(); }

    void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now - _lastPaint < FrameInterval) return;
        float dt = Mathf.Min((float)(now - _last), 0.1f);
        _last = _lastPaint = now;
        if (_stage != null && _stage.Tick(dt)) Repaint();
    }

    void OnGUI()
    {
        if (_item == null)
        {
            _item = new GUIStyle(EditorStyles.label) { padding = new RectOffset(18, 4, 2, 2) };
            _itemSel = new GUIStyle(_item) { normal = { textColor = Color.white, background = Texture2D.grayTexture } };
        }
        DrawList(new Rect(0, 0, ListWidth, position.height));
        DrawPreview(new Rect(ListWidth + 4, 0, position.width - ListWidth - 4, position.height));
    }

    void DrawList(Rect area)
    {
        GUILayout.BeginArea(area);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (var pack in _packs)
        {
            pack.open = EditorGUILayout.Foldout(pack.open, pack.title + " (" + pack.items.Count + ")", true);
            if (!pack.open) continue;
            foreach (var it in pack.items)
            {
                var label = "[" + it.Tag + "] " + it.name + (string.IsNullOrEmpty(it.note) || it.kind == VfxPlayKind.Trail ? "" : "  ⚠");
                if (GUILayout.Button(new GUIContent(label, it.path), it == _sel ? _itemSel : _item)) Select(it);
            }
        }
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    void DrawPreview(Rect area)
    {
        GUILayout.BeginArea(area);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label(_sel == null ? "왼쪽 목록에서 효과를 고르세요" : _sel.name + "  ·  " + _sel.Tag, EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(_sel == null))
                if (GUILayout.Button("다시 재생", EditorStyles.toolbarButton, GUILayout.Width(80))) { _stage.Restart(); Repaint(); }
        }
        if (_sel != null)
        {
            EditorGUILayout.SelectableLabel(_sel.path, EditorStyles.miniLabel, GUILayout.Height(16));
            if (!string.IsNullOrEmpty(_sel.note)) EditorGUILayout.HelpBox(_sel.note, _sel.kind == VfxPlayKind.None ? MessageType.Warning : MessageType.Info);
        }
        var r = GUILayoutUtility.GetRect(10, 10, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (Event.current.type == EventType.Repaint)
        {
            if (_stage.HasEffect || _sel != null) GUI.DrawTexture(r, _stage.Render(r), ScaleMode.StretchToFill, false);
            else EditorGUI.DrawRect(r, VfxPreviewStage.Background);
        }
        GUILayout.EndArea();
    }
}
