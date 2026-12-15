using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>재사용 검증 도구: 플레이 중 대상(예: Forging/Ore)의 보이는 메시 꼭짓점이 장애물 메시(모루·기름통·망치 등) 안에 들어간 프레임을 기록한다.
/// 안쪽 판정 = 꼭짓점에서 위로 쏜 광선이 장애물 삼각형과 교차한 횟수가 홀수(닫힌 메시 기준). 움직이는 장애물은 위치가 바뀐 프레임에 다시 계산.
/// 사용(execute_code): ForgingClearanceProbe.Begin("Forging/Ore", "Environment/Props/Anvil", "Environment/Props/CoalBarrel!"); 이름 끝 ! = 자식 제외(그 오브젝트 메시만).
/// 동작을 진행한 뒤 ForgingClearanceProbe.End() → 장애물별 관통 구간(시각·안쪽 꼭짓점 수) 요약 문자열. 꼭짓점은 maxPoints개로 솎아 검사.</summary>
public static class ForgingClearanceProbe
{
    sealed class Obstacle
    {
        public string Name;
        public MeshFilter[] Filters;
        public Matrix4x4[] Last;
        public readonly List<Vector3> Tris = new List<Vector3>();
        public Bounds Bounds;
        public int Frames, Worst;
        public float WorstTime;
        public readonly List<string> Spans = new List<string>();
        public float SpanStart = -1f, SpanEnd;
        public string SpanLabel = "", WorstLabel = "";
    }

    static readonly Vector3 RayDir = new Vector3(0.0123f, 1f, 0.0071f).normalized;   // 축과 어긋나게(모서리 정렬 방지)
    /// <summary>구간 시작·최악 프레임에 함께 남길 이름(예: 진행 단계). 비워도 됨.</summary>
    public static System.Func<string> Label;
    static Transform _target;
    static Obstacle[] _obstacles;
    static int _frames, _maxPoints;
    static readonly List<Vector3> Points = new List<Vector3>();
    static readonly List<Vector3> Verts = new List<Vector3>();

    public static void Begin(string target, params string[] obstacles) => BeginWith(target, 600, obstacles);

    public static void BeginWith(string target, int maxPoints, params string[] obstacles)
    {
        End();
        _target = GameObject.Find(target).transform;
        _maxPoints = maxPoints;
        _frames = 0;
        _obstacles = new Obstacle[obstacles.Length];
        for (int i = 0; i < obstacles.Length; i++)
        {
            bool own = obstacles[i].EndsWith("!");
            var go = GameObject.Find(own ? obstacles[i].TrimEnd('!') : obstacles[i]);
            var filters = own ? go.GetComponents<MeshFilter>() : go.GetComponentsInChildren<MeshFilter>();
            _obstacles[i] = new Obstacle { Name = obstacles[i], Filters = filters, Last = new Matrix4x4[filters.Length] };
        }
        EditorApplication.update += Tick;
    }

    public static string End()
    {
        EditorApplication.update -= Tick;
        if (_obstacles == null) return "probe not running";
        var sb = new StringBuilder("frames " + _frames + "\n");
        foreach (var o in _obstacles)
        {
            if (o.SpanStart >= 0f) o.Spans.Add(o.SpanStart.ToString("F2") + "~" + o.SpanEnd.ToString("F2"));
            sb.Append(o.Name).Append(": penetrating frames ").Append(o.Frames).Append(", worst ").Append(o.Worst).Append(" verts at t=").Append(o.WorstTime.ToString("F2")).Append(" ").Append(o.WorstLabel);
            if (o.Spans.Count > 0) sb.Append(", spans ").Append(string.Join(" ", o.Spans));
            sb.Append('\n');
        }
        _obstacles = null;
        return sb.ToString();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || !_target) return;
        _frames++;
        CollectPoints();
        foreach (var o in _obstacles)
        {
            Refresh(o);
            int inside = 0;
            foreach (var p in Points) if (o.Bounds.Contains(p) && Inside(o, p)) inside++;
            float t = Time.time;
            if (inside > 0)
            {
                o.Frames++;
                if (inside > o.Worst) { o.Worst = inside; o.WorstTime = t; o.WorstLabel = (Label != null ? Label() : "") + " pos " + _target.position.ToString("F2") + " rot " + _target.eulerAngles.ToString("F0"); }
                if (o.SpanStart < 0f) { o.SpanStart = t; o.SpanLabel = Label != null ? " [" + Label() + "]" : ""; }
                o.SpanEnd = t;
            }
            else if (o.SpanStart >= 0f)
            {
                o.Spans.Add(o.SpanStart.ToString("F2") + "~" + o.SpanEnd.ToString("F2") + o.SpanLabel);
                o.SpanStart = -1f;
            }
        }
    }

    static void CollectPoints()
    {
        Points.Clear();
        int total = 0;
        var filters = _target.GetComponentsInChildren<MeshFilter>();
        foreach (var f in filters) if (Visible(f)) total += f.sharedMesh.vertexCount;
        int stride = Mathf.Max(1, total / Mathf.Max(1, _maxPoints));
        foreach (var f in filters)
        {
            if (!Visible(f)) continue;
            f.sharedMesh.GetVertices(Verts);
            var m = f.transform.localToWorldMatrix;
            for (int i = 0; i < Verts.Count; i += stride) Points.Add(m.MultiplyPoint3x4(Verts[i]));
        }
    }

    static bool Visible(MeshFilter f)
    {
        var r = f.GetComponent<Renderer>();
        return f.sharedMesh && r && r.enabled && r.gameObject.activeInHierarchy;
    }

    static void Refresh(Obstacle o)
    {
        bool moved = o.Tris.Count == 0;
        for (int i = 0; i < o.Filters.Length; i++) moved |= o.Filters[i].transform.localToWorldMatrix != o.Last[i];
        if (!moved) return;
        o.Tris.Clear();
        bool first = true;
        for (int i = 0; i < o.Filters.Length; i++)
        {
            var f = o.Filters[i];
            var m = o.Last[i] = f.transform.localToWorldMatrix;
            var v = f.sharedMesh.vertices;
            var idx = f.sharedMesh.triangles;
            foreach (var k in idx)
            {
                var w = m.MultiplyPoint3x4(v[k]);
                o.Tris.Add(w);
                if (first) { o.Bounds = new Bounds(w, Vector3.zero); first = false; }
                else o.Bounds.Encapsulate(w);
            }
        }
    }

    /// <summary>p에서 위로 쏜 광선과 삼각형 교차 수가 홀수면 안쪽.</summary>
    static bool Inside(Obstacle o, Vector3 p)
    {
        int hits = 0;
        var t = o.Tris;
        for (int i = 0; i + 2 < t.Count; i += 3)
        {
            Vector3 a = t[i], b = t[i + 1], c = t[i + 2];
            if ((p.x < a.x && p.x < b.x && p.x < c.x) || (p.x > a.x && p.x > b.x && p.x > c.x)) continue;   // 거의 수직 광선이라 x·z 범위로 먼저 거름
            if ((p.z < a.z && p.z < b.z && p.z < c.z) || (p.z > a.z && p.z > b.z && p.z > c.z)) continue;
            if (Hit(p, a, b, c)) hits++;
        }
        return (hits & 1) == 1;
    }

    static bool Hit(Vector3 o, Vector3 a, Vector3 b, Vector3 c)   // Moller-Trumbore, 양면
    {
        var e1 = b - a; var e2 = c - a;
        var h = Vector3.Cross(RayDir, e2);
        float det = Vector3.Dot(e1, h);
        if (Mathf.Abs(det) < 1e-12f) return false;
        float inv = 1f / det;
        var s = o - a;
        float u = Vector3.Dot(s, h) * inv;
        if (u < 0f || u > 1f) return false;
        var q = Vector3.Cross(s, e1);
        float v = Vector3.Dot(RayDir, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        return Vector3.Dot(e2, q) * inv > 1e-6f;
    }
}
