using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// VFX 미리보기 창(에디터 전용). 왼쪽 = 선택한 효과의 3D 미리보기와 다시 재생, 오른쪽 = 재생 가능/불가능 → 패키지 → 프리팹 목록.
/// 일반 EditorWindow라 탭 도킹·별도 창 분리가 된다. 작업 씬·Play 모드와 무관하게 동작한다.
/// </summary>
public class VfxPreviewWindow : EditorWindow
{
    const float ListWidth = 300f, FrameInterval = 1f / 30f;

    // 재생 가능/불가능 그룹 아래에 패키지별 목록(열 때 한 번 나눠 둠)
    class Group { public string title; public bool open = true; public int count; public List<VfxPack> packs = new List<VfxPack>(); }
    List<Group> _groups;
    VfxEntry _sel;
    VfxPreviewStage _stage;
    Vector2 _scroll;
    double _last, _lastPaint, _lastChrome;
    GUIStyle _item, _itemSel;

    [MenuItem("EndlessBlade/VFX 미리보기")]
    public static void OpenOrRestore()
    {
        var w = GetWindow<VfxPreviewWindow>("VFX 미리보기");
        VfxWindowChrome.Restore(w);
        w.Show(); w.Focus();
    }

    void OnEnable()
    {
        var packs = VfxCatalog.Load();
        _groups = new List<Group> { Split(packs, "재생 가능", true), Split(packs, "재생 불가능", false) };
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

    static Group Split(List<VfxPack> packs, string title, bool playable)
    {
        var g = new Group { title = title };
        foreach (var p in packs)
        {
            var sub = new VfxPack { title = p.title, items = p.items.FindAll(e => (e.kind != VfxPlayKind.None) == playable) };
            if (sub.items.Count == 0) continue;
            g.packs.Add(sub); g.count += sub.items.Count;
        }
        return g;
    }

    public void Select(VfxEntry e) { _sel = e; _stage.Load(e); Repaint(); }

    void Tick()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now - _lastPaint < FrameInterval) return;
        float dt = Mathf.Min((float)(now - _last), 0.1f);
        _last = _lastPaint = now;
        if (now - _lastChrome > 1.0) { _lastChrome = now; VfxWindowChrome.EnableMinimize(this); }   // 떼어 낼 때마다 최소화 버튼을 다시 켠다
        if (_stage != null && _stage.Tick(dt)) Repaint();
    }

    void OnGUI()
    {
        if (_item == null)
        {
            _item = new GUIStyle(EditorStyles.label) { padding = new RectOffset(36, 4, 2, 2) };
            _itemSel = new GUIStyle(_item) { normal = { textColor = Color.white, background = Texture2D.grayTexture } };
        }
        DrawPreview(new Rect(0, 0, position.width - ListWidth - 4, position.height));
        DrawList(new Rect(position.width - ListWidth, 0, ListWidth, position.height));
    }

    void DrawList(Rect area)
    {
        GUILayout.BeginArea(area);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        foreach (var g in _groups)
        {
            g.open = EditorGUILayout.Foldout(g.open, g.title + " (" + g.count + ")", true, EditorStyles.foldoutHeader);
            if (!g.open) continue;
            EditorGUI.indentLevel++;
            foreach (var pack in g.packs)
            {
                pack.open = EditorGUILayout.Foldout(pack.open, pack.title + " (" + pack.items.Count + ")", true);
                if (!pack.open) continue;
                foreach (var it in pack.items)
                {
                    var label = "[" + it.Tag + "] " + it.name + (string.IsNullOrEmpty(it.note) || it.kind != VfxPlayKind.OneShot && it.kind != VfxPlayKind.Loop ? "" : "  ⚠");
                    if (GUILayout.Button(new GUIContent(label, it.path), it == _sel ? _itemSel : _item)) Select(it);
                }
            }
            EditorGUI.indentLevel--;
        }
        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    void DrawPreview(Rect area)
    {
        GUILayout.BeginArea(area);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            GUILayout.Label(_sel == null ? "오른쪽 목록에서 효과를 고르세요" : _sel.name + "  ·  " + _sel.Tag, EditorStyles.boldLabel);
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
