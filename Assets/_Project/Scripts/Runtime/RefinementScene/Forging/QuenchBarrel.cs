using System;
using System.Collections;
using UnityEngine;

/// <summary>기름 담금질 통(CoalBarrel). 집게로 든 칼날을 통 입구 위에 칼끝을 아래로 정렬한 뒤(옆 이동은 여기서만) 날 몸체 밑동이 잠길 때까지 수직으로 담그고,
/// 다 식으면 날 전체가 입구를 빠져나올 때까지 수직으로 꺼낸다(PoseTween 재사용, 일시 정지 땐 멈춤).
/// 칼끝이 기름 수면(별도 오브젝트)에 처음 닿는 순간 연기·치익 소리를 한 번 내고, 수면 물결·지속 연기·기포는 QuenchFx에 맡긴다(닿음·빠짐 시점만 알림).</summary>
public class QuenchBarrel : MonoBehaviour
{
    [Tooltip("통 터치 콜라이더")]
    [SerializeField] Collider touch;
    [Tooltip("기름 수면(별도 오브젝트). 원점 = 수면 가운데")]
    [SerializeField] Transform oil;
    [SerializeField] ParticleSystem smoke;
    [SerializeField] AudioSource sfx;
    [SerializeField] AudioClip sizzle;
    [Tooltip("담금질 연출(수면 물결·지속 연기·기포). 비우면 위 연기·소리만")]
    [SerializeField] QuenchFx fx;
    [Tooltip("기름 상태(쓴 횟수·색·갈기)")]
    [SerializeField] BarrelOil state;
    [Tooltip("긴 칼날이 수직에서 기울 수 있는 최대 각도(도). 손잡이 쪽이 플레이어 쪽")]
    [SerializeField, Range(0f, 80f)] float tilt = 15f;
    [Tooltip("수면에서 통 안쪽 바닥까지 깊이(m). 칼끝은 날 몸체 밑동이 잠길 때까지 들어가되 여기 닿지 않음")]
    [SerializeField, Min(0.1f)] float oilDepth = 0.87f;
    [Tooltip("칼끝과 바닥, 가드·손잡이와 통 입구 사이에 남길 간격(m)")]
    [SerializeField, Min(0f)] float clearance = 0.015f;
    [Tooltip("통을 통과하는 경로에서 가장 좁은 안쪽 반지름(m)")]
    [SerializeField, Min(0.01f)] float innerRadius = 0.256f;
    [Tooltip("수면에서 통 입구 가장자리 꼭대기까지 높이(m)")]
    [SerializeField, Min(0f)] float rimHeight = 0.16f;
    [Tooltip("옆으로 옮길 때 칼끝을 입구 가장자리보다 띄울 높이(m)")]
    [SerializeField, Min(0f)] float rimClearance = 0.06f;
    [Tooltip("소리 볼륨(0~1)")]
    [SerializeField, Range(0f, 1f)] float sizzleVolume = 1f;
    [Tooltip("통 위로 옮기는 시간(초)")]
    [SerializeField, Min(0.05f)] float moveSeconds = 0.6f;
    [Tooltip("수면에 닿은 뒤 깊이까지 담그는 시간(초)")]
    [SerializeField, Min(0.05f)] float dipSeconds = 0.7f;

    public Collider Touch => touch;
    /// <summary>담긴 기름의 상태.</summary>
    public BarrelOil Oil => state;
    /// <summary>기름 수면 가운데(월드).</summary>
    public Vector3 Surface => oil.position;
    /// <summary>기름 속 냉각 진행도(0~1). 연기·기포 세기에 쓴다(비우면 0 = 최대 세기 유지).</summary>
    public Func<float> Cooling { get; set; }

    /// <summary>ore를 칼끝부터 담근다. 수면에 닿는 순간 onSurface, cooled()가 참이 되면 꺼낸다.</summary>
    public IEnumerator Dip(OreView ore, Transform viewer, Action onSurface, Func<bool> cooled)
    {
        var t = ore.transform;
        var away = Vector3.ProjectOnPlane(oil.position - viewer.position, Vector3.up);
        away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
        float body = ore.Length * (1f - ore.Design.tang);
        var axis = Vector3.Cross(Vector3.down, away);
        float best = float.NegativeInfinity, depth = 0f, tipOffset = 0f;
        var tipDir = Vector3.down;
        var rot = Quaternion.LookRotation(tipDir, away);
        // 긴 날은 여러 각도를 비교해 벽과 바닥 여유를 유지하면서 날 몸체를 가장 많이 담근다.
        for (float angle = 5f; angle <= tilt; angle += 1f)
        {
            var direction = Quaternion.AngleAxis(angle, axis) * Vector3.down;
            var rotation = Quaternion.LookRotation(direction, away);
            float projection = body * -direction.y;
            float safeDepth = Mathf.Min(oilDepth - clearance - 0.006f, projection + 0.007f);
            float offset;
            if (!TryCenterPath(ore, rotation, away, safeDepth, out offset))
            {
                float low = 0f, high = safeDepth;
                for (int step = 0; step < 8; step++)
                {
                    float middle = (low + high) * 0.5f;
                    if (TryCenterPath(ore, rotation, away, middle, out _)) low = middle;
                    else high = middle;
                }
                safeDepth = low;
                if (!TryCenterPath(ore, rotation, away, safeDepth, out offset)) continue;
            }
            if (safeDepth - projection <= best) continue;
            best = safeDepth - projection;
            depth = safeDepth;
            tipOffset = offset;
            tipDir = direction;
            rot = rotation;
            if (best >= 0.0069f) break;
        }
        var tip = rot * ore.TipLocal;

        Vector3 At(float height) => oil.position + away * tipOffset + Vector3.up * height - tip;
        Vector3 Waterline() => WaterlineOf(t.position + t.rotation * ore.TipLocal, tipDir);
        float above = rimHeight + rimClearance;
        float speed = Mathf.Max(depth, 0.01f) / dipSeconds;   // 수직 이동 속도(m/초)
        yield return PoseTween.Move(t, At(above), rot, moveSeconds, 0.1f);    // 입구 위 정렬
        yield return Straight(t, At(0f), above / speed);                       // 수직으로 내려 수면에 닿음
        var contact = oil.position + away * tipOffset;
        Splash(contact);
        if (fx) fx.Enter(contact, dipSeconds, Waterline, Cooling);
        onSurface();
        yield return Straight(t, At(-depth), dipSeconds);
        while (!cooled()) yield return null;
        yield return Straight(t, At(0f), depth / speed);                       // 칼끝이 수면을 빠져나옴
        if (fx) fx.Exit(Waterline());
        yield return Straight(t, At(above), above / speed);                    // 날 전체가 입구를 빠져나올 때까지 수직(같은 속도)
    }

    // 수직으로 내릴 때 입구를 지나는 점마다 허용되는 칼끝의 수평 위치를 교집합으로 좁힌다.
    // 가드가 테두리 안에 들어가면 수면까지 함께 내릴 수 있다.
    bool TryCenterPath(OreView ore, Quaternion rot, Vector3 away, float depth, out float offset)
    {
        float radius = innerRadius - clearance;
        float min = -radius, max = radius;
        var across = Vector3.Cross(Vector3.up, away);
        var tip = ore.TipLocal;
        void Include(Vector3 point)
        {
            var relative = rot * (point - tip);
            if (relative.y > depth + rimHeight + clearance) return;
            float x = Vector3.Dot(relative, across);
            float center = -Vector3.Dot(relative, away);
            if (Mathf.Abs(x) > radius) { min = 1f; max = -1f; return; }
            float span = Mathf.Sqrt(radius * radius - x * x);
            min = Mathf.Max(min, center - span);
            max = Mathf.Min(max, center + span);
        }

        foreach (var point in ore.ShapePoints) Include(point);
        var fittings = ore.ActiveFittings;
        if (fittings)
        {
            foreach (var part in fittings.GetComponentsInChildren<MeshFilter>())
            {
                var toOre = ore.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                foreach (var point in part.sharedMesh.vertices) Include(toOre.MultiplyPoint3x4(point));
            }
        }
        offset = (min + max) * 0.5f;
        return min <= max;
    }

    /// <summary>자세는 그대로 두고 일정한 속도로 곧게 옮긴다(닿는 순간이 정확히 끝 프레임).</summary>
    static IEnumerator Straight(Transform t, Vector3 to, float seconds)
    {
        var from = t.position;
        for (float k = 0f; ;)
        {
            k = Mathf.Min(1f, k + Time.deltaTime / Mathf.Max(0.01f, seconds));
            t.position = Vector3.Lerp(from, to, k);
            if (k >= 1f) yield break;   // 도착 프레임에 바로 다음 동작(수면 접촉 소리)으로
            yield return null;
        }
    }

    /// <summary>칼날(칼끝 tip, 방향 dir = 칼끝 쪽)이 수면 높이를 지나는 점. 칼끝이 수면 위면 칼끝 바로 아래 수면.</summary>
    Vector3 WaterlineOf(Vector3 tip, Vector3 dir)
    {
        float below = oil.position.y - tip.y;
        if (below <= 0f || dir.y > -1e-3f) return new Vector3(tip.x, oil.position.y, tip.z);
        return tip - dir * (below / -dir.y);
    }

    void Splash(Vector3 point)
    {
        if (smoke) { smoke.transform.position = point; smoke.Play(true); }
        if (sfx && sizzle) sfx.PlayOneShot(sizzle, sizzleVolume);
    }
}
