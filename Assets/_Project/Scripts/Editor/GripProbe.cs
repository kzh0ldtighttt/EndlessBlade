using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>재사용 검증 도구: 플레이 중 장갑이 도구를 쥐는 과정을 일정 간격으로 기록한다.
/// 사용(execute_code): GripProbe.Begin("Hands/GloveL", 0.05f, 8) → 동작 진행 → GripProbe.End("경로.png").
/// 이미지: 열 = 시각, 행 = 1인칭·바깥 옆·위·손바닥 쪽. 수치(mm): 손잡이 안으로 파고든 깊이(엄지/손가락/손바닥), 엄지 끝 두 마디가 장갑 다른 곳을 파고든 깊이,
/// 손잡이 중심이 손가락과 엄지로 둘러싼 안쪽에 있는지(in/OUT), 두 손잡이 중심 간격.</summary>
public static class GripProbe
{
    const int W = 300, H = 230;
    static readonly string[] Names = { "thumb", "index", "middle", "ring", "pinky" };

    /// <summary>손잡이 하나: 손 근처 단면(중심·반폭)을 축을 따라 나눠 둔 것(기준 Transform 로컬).</summary>
    sealed class Handle
    {
        public string Name;
        public Transform Root, Mesh;
        public Quaternion ToAxis;
        public Vector3 Origin;
        public readonly List<Vector4> Slices = new List<Vector4>();   // x,y 중심, z,w 반폭
        public const float Step = 0.02f, Half = 0.1f;

        public bool Section(Vector3 world, out Vector2 offset, out Vector2 size)
        {
            var p = ToAxis * (Root.InverseTransformPoint(world) - Origin);
            float s = Mathf.Clamp((p.z + Half) / Step - 0.5f, 0f, Slices.Count - 1.001f);
            int i = (int)s;
            var c = Vector4.Lerp(Slices[i], Slices[i + 1], s - i);
            offset = new Vector2(p.x - c.x, p.y - c.y);
            size = new Vector2(c.z, c.w);
            return Mathf.Abs(p.z) < Half;
        }

        public Vector3 Center => Root.TransformPoint(Origin + Quaternion.Inverse(ToAxis) * new Vector3(Slices[Slices.Count / 2].x, Slices[Slices.Count / 2].y, 0f));
        public Vector3 Axis => Root.TransformDirection(Quaternion.Inverse(ToAxis) * Vector3.forward);
    }

    static Transform _glove;
    static SkinnedMeshRenderer _skin;
    static int[] _part;      // 꼭짓점이 속한 곳: 0 손바닥, 1 엄지 뿌리, 2 엄지 끝 두 마디, 3 손가락
    static Transform[,] _bones;
    static readonly List<Handle> Handles = new List<Handle>();
    static readonly List<Texture2D> Shots = new List<Texture2D>();
    static readonly StringBuilder Log = new StringBuilder();
    static Mesh _baked;
    static Camera _camera;
    static float _every, _next, _start;
    static int _max;
    static float _worstThumb, _worstFinger, _worstSelf;
    static int _frames, _outFrames;
    static string _selfAt = "";

    public static void Begin(string glove, float every, int maxShots)
    {
        End(null);
        _glove = GameObject.Find(glove).transform;
        _skin = _glove.GetComponentInChildren<SkinnedMeshRenderer>();
        _baked = new Mesh();
        _bones = new Transform[5, 4];
        foreach (var t in _glove.GetComponentsInChildren<Transform>())
            for (int f = 0; f < 5; f++)
                for (int k = 0; k < 4; k++)
                    if (t.name == Names[f] + (k < 3 ? (k + 1).ToString() : "_tip")) _bones[f, k] = t;
        var weights = _skin.sharedMesh.boneWeights;
        _part = new int[weights.Length];
        for (int i = 0; i < weights.Length; i++)
        {
            string n = _skin.bones[weights[i].boneIndex0].name;
            _part[i] = n == "thumb1" || n.StartsWith("thumb") && weights[i].weight0 < 0.9f ? 1 : n.StartsWith("thumb") ? 2 : n == "hand" ? 0 : 3;
        }
        FindHandles(_glove.name.EndsWith("L"));
        _camera = new GameObject("GripProbeCamera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
        _camera.enabled = false;
        var lamp = _camera.gameObject.AddComponent<Light>();   // 어두운 씬에서도 손가락이 보이게, 찍는 순간만 켬
        lamp.type = LightType.Point; lamp.range = 2f; lamp.intensity = 1.6f; lamp.enabled = false;
        _every = every;
        _max = maxShots;
        _start = _next = Time.time;
        EditorApplication.update += Tick;
    }

    public static string End(string path)
    {
        EditorApplication.update -= Tick;
        if (!_glove) return "probe not running";
        if (path != null && Shots.Count > 0)
        {
            var sheet = new Texture2D(W * Shots.Count, H * 4);
            for (int i = 0; i < Shots.Count; i++) sheet.SetPixels(i * W, 0, W, H * 4, Shots[i].GetPixels());
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }
        foreach (var s in Shots) Object.DestroyImmediate(s);
        if (_camera) Object.DestroyImmediate(_camera.gameObject);
        Object.DestroyImmediate(_baked);
        var result = "frames " + _frames + " worst thumb " + Mm(_worstThumb) + " finger " + Mm(_worstFinger) + " self " + Mm(_worstSelf) + " (last: " + _selfAt + ") out " + _outFrames + "\n" + Log;
        foreach (var h in Handles) if (h.Root) Object.DestroyImmediate(h.Root.gameObject);
        Shots.Clear(); Log.Length = 0; Handles.Clear();
        _worstThumb = _worstFinger = _worstSelf = 0f;
        _frames = _outFrames = 0;
        _glove = null;
        return result;
    }

    /// <summary>지금 자세를 손 기준 네 방향(엄지 쪽·손바닥·손끝·손등)에서 크게 찍는다.</summary>
    public static void Still(string glove, string path)
    {
        const int size = 480;
        var root = GameObject.Find(glove).transform;
        var fingers = root.GetComponent<GloveFingers>();
        var center = root.TransformPoint(fingers.PalmLocal - fingers.BackLocal * 0.03f);
        Vector3 thumb = root.TransformDirection(fingers.ThumbLocal), back = root.TransformDirection(fingers.BackLocal), tip = root.TransformDirection(fingers.FingerLocal);
        var from = new[] { thumb - back * 0.15f, -back + thumb * 0.3f, tip - back * 0.4f, back };
        var up = new[] { back, tip, back, tip };
        var camera = new GameObject("GripProbeStill").AddComponent<Camera>();
        var lamp = camera.gameObject.AddComponent<Light>();
        lamp.type = LightType.Point; lamp.range = 2f; lamp.intensity = 1.2f;
        var target = RenderTexture.GetTemporary(size, size, 24);
        var sheet = new Texture2D(size * 4, size);
        for (int v = 0; v < 4; v++)
        {
            camera.CopyFrom(Camera.main);
            camera.targetTexture = target;
            camera.fieldOfView = 34f;
            camera.nearClipPlane = 0.02f;
            camera.transform.position = center + from[v].normalized * 0.42f;
            camera.transform.LookAt(center, up[v]);
            camera.Render();
            RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, size, size), v * size, 0);
        }
        RenderTexture.active = null;
        camera.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        File.WriteAllBytes(path, sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        Object.DestroyImmediate(camera.gameObject);
    }

    static void FindHandles(bool left)
    {
        if (left)
        {
            var jaw = Object.FindAnyObjectByType<TongsJaw>().transform;
            var anchor = jaw.InverseTransformPoint(GameObject.Find("PH_HandL").transform.position);
            foreach (var arm in new[] { "ArmA", "ArmB" }) Handles.Add(Track(jaw.Find(arm), jaw, anchor, Vector3.forward));
            return;
        }
        var hammer = Object.FindAnyObjectByType<HammerRig>().transform;
        var hand = GameObject.Find("PH_HandR").transform;
        var axis = new SerializedObject(GameObject.Find("Hands/GloveR").GetComponent<HandReach>()).FindProperty("handleAxis").vector3Value;
        Handles.Add(Track(hammer, hammer, hammer.InverseTransformPoint(hand.position), hammer.InverseTransformDirection(hand.TransformDirection(axis))));
    }

    /// <summary>frame 로컬 anchor를 지나는 축 둘레의 단면을 재도록 준비한다(기준 = frame 자리, 크기 1).</summary>
    static Handle Track(Transform mesh, Transform frame, Vector3 anchor, Vector3 axis)
    {
        var h = new Handle { Name = mesh.name, Mesh = mesh, Root = new GameObject("GripProbeHandle") { hideFlags = HideFlags.HideAndDontSave }.transform };
        h.Root.SetPositionAndRotation(frame.position, frame.rotation);
        h.Root.SetParent(frame, true);
        h.Origin = h.Root.InverseTransformPoint(frame.TransformPoint(anchor));
        h.ToAxis = Quaternion.Inverse(Quaternion.LookRotation(h.Root.InverseTransformDirection(frame.TransformDirection(axis))));
        Slice(h);
        return h;
    }

    /// <summary>지금 메시(휜 손잡이 포함)의 단면을 다시 잰다.</summary>
    static void Slice(Handle h)
    {
        var mesh = h.Mesh;
        h.Slices.Clear();
        int n = Mathf.RoundToInt(2f * Handle.Half / Handle.Step);
        var min = new Vector2[n]; var max = new Vector2[n];
        for (int i = 0; i < n; i++) { min[i] = Vector2.one * 9f; max[i] = -min[i]; }
        foreach (var v in mesh.GetComponent<MeshFilter>().sharedMesh.vertices)
        {
            var p = h.ToAxis * (h.Root.InverseTransformPoint(mesh.TransformPoint(v)) - h.Origin);
            for (int i = 0; i < n; i++)
            {
                if (Mathf.Abs(p.z + Handle.Half - (i + 0.5f) * Handle.Step) > Handle.Step) continue;
                min[i] = Vector2.Min(min[i], p);
                max[i] = Vector2.Max(max[i], p);
            }
        }
        for (int i = 0; i < n; i++)
        {
            if (max[i].x < min[i].x) { h.Slices.Add(i > 0 ? h.Slices[i - 1] : new Vector4(0f, 0f, 0.001f, 0.001f)); continue; }
            var c = (min[i] + max[i]) * 0.5f; var s = (max[i] - min[i]) * 0.5f;
            h.Slices.Add(new Vector4(c.x, c.y, s.x, s.y));
        }
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !_glove) return;
        _frames++;
        if (Handles.Count > 1) foreach (var h in Handles) Slice(h);
        _skin.BakeMesh(_baked, true);
        var points = _baked.vertices; var normals = _baked.normals;
        var space = _skin.transform.localToWorldMatrix;
        for (int i = 0; i < points.Length; i++) { points[i] = space.MultiplyPoint3x4(points[i]); normals[i] = space.MultiplyVector(normals[i]).normalized; }
        float thumb = 0f, finger = 0f, palm = 0f;
        for (int i = 0; i < points.Length; i++)
            foreach (var h in Handles)
            {
                if (!h.Section(points[i], out var d, out var s)) continue;
                float depth = (1f - Mathf.Sqrt(d.x * d.x / (s.x * s.x) + d.y * d.y / (s.y * s.y))) * Mathf.Min(s.x, s.y);
                if (depth <= 0f) continue;
                if (_part[i] == 0) palm = Mathf.Max(palm, depth);
                else if (_part[i] == 3) finger = Mathf.Max(finger, depth);
                else thumb = Mathf.Max(thumb, depth);
            }
        float self = Self(points, normals);
        string inside = "";
        foreach (var h in Handles) inside += Enclosed(h) ? "in " : "OUT ";
        bool near = Vector3.Distance(Handles[0].Center, _bones[2, 0].position) < 0.14f;
        if (near)
        {
            _worstThumb = Mathf.Max(_worstThumb, thumb); _worstFinger = Mathf.Max(_worstFinger, finger); _worstSelf = Mathf.Max(_worstSelf, self);
            if (inside.Contains("OUT")) _outFrames++;
        }
        if (Time.time < _next || Shots.Count >= _max) return;
        _next = Time.time + _every;
        Log.Append("t ").Append((Time.time - _start).ToString("F2")).Append(" thumb ").Append(Mm(thumb)).Append(" finger ").Append(Mm(finger)).Append(" palm ").Append(Mm(palm))
            .Append(" self ").Append(Mm(self)).Append(' ').Append(inside);
        if (Handles.Count > 1) Log.Append("gap ").Append(Mm(Vector3.Distance(Handles[0].Center, Handles[1].Center)));
        Log.Append('\n');
        Shoot();
    }

    /// <summary>엄지 끝 두 마디 꼭짓점이 손바닥·손가락 표면 안쪽으로 들어간 최대 깊이(가장 가까운 꼭짓점의 법선 기준).</summary>
    static float Self(Vector3[] points, Vector3[] normals)
    {
        float worst = 0f;
        _selfAt = "";
        for (int i = 0; i < points.Length; i++)
        {
            if (_part[i] != 2) continue;
            float best = 0.02f * 0.02f; int at = -1;
            for (int j = 0; j < points.Length; j++)
            {
                if (_part[j] == 1 || _part[j] == 2) continue;
                float d = (points[j] - points[i]).sqrMagnitude;
                if (d < best) { best = d; at = j; }
            }
            float depth = at < 0 ? 0f : Vector3.Dot(points[at] - points[i], normals[at]);
            if (depth <= worst) continue;
            worst = depth;
            _selfAt = (_part[at] == 0 ? "palm " : "finger ") + (_glove.InverseTransformPoint(points[i]) * 1000f).ToString("F0") + " from bone " + _skin.bones[_skin.sharedMesh.boneWeights[i].boneIndex0].name;
        }
        return worst;
    }

    /// <summary>손잡이 중심이 (검지·중지 마디 → 엄지 끝 → 엄지 뿌리)로 이은 다각형 안에 있는지, 손잡이 축에 수직인 면에서 본다.</summary>
    static bool Enclosed(Handle h)
    {
        var q = Quaternion.Inverse(Quaternion.LookRotation(h.Axis));
        Vector2 c = q * h.Center;
        for (int f = 1; f <= 2; f++)
        {
            var poly = new List<Vector2>();
            for (int k = 0; k < 4; k++) poly.Add(q * _bones[f, k].position);
            for (int k = 3; k >= 0; k--) poly.Add(q * _bones[0, k].position);
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if (poly[i].y > c.y != poly[j].y > c.y && c.x < (poly[j].x - poly[i].x) * (c.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
            if (inside) return true;
        }
        return false;
    }

    static void Shoot()
    {
        var main = Camera.main;
        var shot = new Texture2D(W, H * 4);
        var body = Quaternion.Euler(0f, main.transform.eulerAngles.y, 0f);
        var center = (_bones[2, 0].position + _bones[0, 1].position) * 0.5f;
        float side = _glove.name.EndsWith("L") ? -1f : 1f;
        var from = new[] { Vector3.zero, body * new Vector3(side, 0.15f, 0f), body * new Vector3(0f, 1f, -0.05f), body * new Vector3(-side, 0.1f, 0.5f) };
        var target = RenderTexture.GetTemporary(W, H, 24);
        var before = RenderTexture.active;
        _camera.GetComponent<Light>().enabled = true;
        for (int v = 0; v < 4; v++)
        {
            _camera.CopyFrom(main);
            _camera.targetTexture = target;
            _camera.enabled = false;
            if (v > 0)
            {
                _camera.fieldOfView = 34f;
                _camera.nearClipPlane = 0.02f;
                _camera.transform.position = center + from[v].normalized * 0.48f;
                _camera.transform.LookAt(center, v == 2 ? body * Vector3.forward : Vector3.up);
            }
            _camera.Render();
            RenderTexture.active = target;
            shot.ReadPixels(new Rect(0, 0, W, H), 0, (3 - v) * H);
        }
        _camera.targetTexture = null;
        _camera.GetComponent<Light>().enabled = false;
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(target);
        shot.Apply();
        Shots.Add(shot);
    }

    static string Mm(float m) => (m * 1000f).ToString("F0");
}
