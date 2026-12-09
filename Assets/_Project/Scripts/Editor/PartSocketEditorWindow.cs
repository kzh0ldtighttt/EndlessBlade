using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 에디터 전용 작업 도구 (앱 사용자는 접근 불가, 빌드에 포함되지 않음).
/// 칼날 모델마다 "가드/손잡이가 어디에 붙는지"를 Scene 뷰에서 눈으로 보며 잡는다.
/// 소켓마다 그 자리에 붙을 파츠(가드, 손잡이…)를 불투명하게 함께 보여준다. 결과는 칼날 PartDefinition에 저장된다.
/// </summary>
public class PartSocketEditorWindow : EditorWindow
{
    PartDefinition _blade;
    List<PartDefinition> _blades = new List<PartDefinition>(), _all = new List<PartDefinition>();
    int _selected;
    bool _showParts = true;
    GameObject _root;
    Transform _bladeTr;
    SerializedObject _so;
    Vector2 _scroll;

    [MenuItem("EndlessBlade/Blade Socket Editor")]
    static void Open() => GetWindow<PartSocketEditorWindow>("Blade Socket Editor");

    void OnEnable()
    {
        SceneView.duringSceneGui += OnScene;
        EditorApplication.playModeStateChanged += _ => Cleanup();
        Reload();
    }

    void OnDisable() { SceneView.duringSceneGui -= OnScene; Cleanup(); }

    void Reload()
    {
        _all = AssetDatabase.FindAssets("t:PartDefinition").Select(g => AssetDatabase.LoadAssetAtPath<PartDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(p => p).ToList();
        _blades = _all.Where(p => p.slot == PartSlot.Blade).ToList();
        if (_blade == null && _blades.Count > 0) Select(_blades[0]);
    }

    void Cleanup() { if (_root) DestroyImmediate(_root); _root = null; _bladeTr = null; }

    void Select(PartDefinition blade)
    {
        _blade = blade; _selected = 0;
        _so = blade ? new SerializedObject(blade) : null;
        Rebuild(true);
    }

    void OnGUI()
    {
        if (_blades.Count == 0) { EditorGUILayout.HelpBox("칼날(slot=Blade) PartDefinition이 없습니다.", MessageType.Warning); if (GUILayout.Button("다시 찾기")) Reload(); return; }
        int cur = Mathf.Max(0, _blades.IndexOf(_blade));
        int pick = EditorGUILayout.Popup("칼날", cur, _blades.Select(b => b.name).ToArray());
        if (pick != cur || _blade == null) Select(_blades[pick]);
        if (_so == null) return;

        _so.Update();
        EditorGUILayout.HelpBox("Scene 뷰에서 청록 구를 끌어 위치를, 반경 핸들로 붙는 범위를 정하세요. (W 이동 / E 회전)", MessageType.Info);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.PropertyField(_so.FindProperty("scale"));
        _showParts = EditorGUILayout.Toggle("붙는 파츠 같이 보기", _showParts);
        var sockets = _so.FindProperty("sockets");
        EditorGUILayout.LabelField("붙는 자리 (소켓)", EditorStyles.boldLabel);
        for (int i = 0; i < sockets.arraySize; i++)
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Toggle(_selected == i, "선택", "Button", GUILayout.Width(50))) _selected = i;
            if (GUILayout.Button("삭제", GUILayout.Width(50))) { sockets.DeleteArrayElementAtIndex(i); _selected = 0; break; }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.PropertyField(sockets.GetArrayElementAtIndex(i), true);
        }
        if (GUILayout.Button("소켓 추가")) { sockets.arraySize++; _selected = sockets.arraySize - 1; }
        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("정면 보기")) FrontView();
        if (GUILayout.Button("측면 보기")) FrontView(90);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndScrollView();
        if (_so.ApplyModifiedProperties()) { EditorUtility.SetDirty(_blade); Rebuild(false); }
    }

    void Rebuild(bool frame)
    {
        Cleanup();
        if (_blade == null || _blade.prefab == null) return;
        _root = EditorUtility.CreateGameObjectWithHideFlags("__BladeAuthoring", HideFlags.HideAndDontSave);
        var b = Spawn(_blade, _root.transform);
        b.transform.localScale = _blade.scale;
        _bladeTr = b.transform;
        if (_showParts && _blade.sockets != null)
            foreach (var s in _blade.sockets)
            {
                var part = _all.FirstOrDefault(p => p.slot == s.accepts && p.prefab);
                if (part == null) continue;
                var pose = AttachMath.Place(new Pose(_bladeTr.TransformPoint(s.position), _bladeTr.rotation * Quaternion.Euler(s.euler)), part.plug, part.scale);
                var go = Spawn(part, _root.transform);
                go.transform.SetPositionAndRotation(pose.position, pose.rotation);
                go.transform.localScale = part.scale;
            }
        if (frame) FrontView();
        SceneView.RepaintAll();
    }

    static GameObject Spawn(PartDefinition def, Transform parent)
    {
        var go = Instantiate(def.prefab, parent);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
        PartVisuals.ApplyGloss(go, def);
        return go;
    }

    void FrontView(float yaw = 0)
    {
        var sv = SceneView.lastActiveSceneView;
        if (sv == null || _bladeTr == null) return;
        sv.in2DMode = false;
        sv.LookAt(_bladeTr.position, Quaternion.Euler(0, yaw, 0), 2.2f, true);
    }

    void OnScene(SceneView sv)
    {
        if (_blade == null || _bladeTr == null || _so == null) return;
        _so.Update();
        var sockets = _so.FindProperty("sockets");
        for (int i = 0; i < sockets.arraySize; i++) DrawPoint(sockets.GetArrayElementAtIndex(i), i);
        if (_so.ApplyModifiedProperties()) { EditorUtility.SetDirty(_blade); Rebuild(false); Repaint(); }
    }

    void DrawPoint(SerializedProperty p, int index)
    {
        var pos = p.FindPropertyRelative("position"); var eul = p.FindPropertyRelative("euler"); var rad = p.FindPropertyRelative("radius");
        var host = _bladeTr;
        var world = host.TransformPoint(pos.vector3Value);
        var rot = host.rotation * Quaternion.Euler(eul.vector3Value);
        float size = HandleUtility.GetHandleSize(world) * 0.08f;
        bool sel = _selected == index;
        Handles.color = sel ? Color.cyan : new Color(0, 1, 1, 0.5f);
        Handles.Label(world + Vector3.up * size * 3f, p.FindPropertyRelative("id").stringValue + " → " + (PartSlot)p.FindPropertyRelative("accepts").enumValueIndex);
        Handles.DrawWireDisc(world, SceneView.lastActiveSceneView.camera.transform.forward, rad.floatValue);   // 붙는 범위
        if (!sel)
        {
            if (Handles.Button(world, rot, size, size, Handles.SphereHandleCap)) { _selected = index; Repaint(); }
            return;
        }
        rad.floatValue = Mathf.Max(0.01f, Handles.RadiusHandle(Quaternion.identity, world, rad.floatValue));
        if (Tools.current == Tool.Rotate)
        {
            var nr = Handles.RotationHandle(rot, world);
            if (nr != rot) eul.vector3Value = (Quaternion.Inverse(host.rotation) * nr).eulerAngles;
        }
        else
        {
            var np = Handles.PositionHandle(world, rot);
            if (np != world) pos.vector3Value = host.InverseTransformPoint(np);
        }
    }
}
