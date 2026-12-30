using System;
using System.Collections;
using UnityEngine;

/// <summary>기름 담금질 통(CoalBarrel). 집게로 든 칼날을 통 정중앙 위에 수직으로 세운 뒤(옆 이동은 여기서만) 그대로 곧게 담그고(바닥·벽·입구에 닿기 전까지. 긴 칼날은 덜 잠겨도 됨),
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
    [Tooltip("수면에서 통 안쪽 바닥까지 깊이(m). 칼끝은 여기 닿지 않음")]
    [SerializeField, Min(0.1f)] float oilDepth = 0.87f;
    [Tooltip("칼끝과 바닥, 칼날과 통 벽·입구, 가드와 수면 사이에 남길 간격(m)")]
    [SerializeField, Min(0f)] float clearance = 0.015f;
    [Tooltip("통에서 가장 좁은 안쪽 반지름(m)")]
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
        var rot = Quaternion.LookRotation(Vector3.down, away);
        var tip = rot * ore.TipLocal;   // 폭·두께의 가운데라 휘거나 비대칭인 칼날도 통 가운데에 온다
        float depth = Depth(ore);

        Vector3 At(float height) => oil.position + Vector3.up * height - tip;
        Vector3 Contact() => oil.position;
        float above = rimHeight + rimClearance;
        float speed = Mathf.Max(depth, 0.01f) / dipSeconds;   // 수직 이동 속도(m/초)
        yield return PoseTween.Move(t, At(above), rot, moveSeconds, 0.1f);    // 입구 위 정렬
        yield return Straight(t, At(0f), above / speed);                       // 수직으로 내려 수면에 닿음
        Splash(oil.position);
        if (fx) fx.Enter(oil.position, dipSeconds, Contact, Cooling);
        onSurface();
        yield return Straight(t, At(-depth), dipSeconds);
        while (!cooled()) yield return null;
        yield return Straight(t, At(0f), depth / speed);                       // 칼끝이 수면을 빠져나옴
        if (fx) fx.Exit(oil.position);
        yield return Straight(t, At(above), above / speed);                    // 날 전체가 입구를 빠져나올 때까지 수직(같은 속도)
    }

    /// <summary>수직으로 세운 칼날의 칼끝이 수면 아래로 내려가는 깊이: 날 몸체가 다 잠기거나, 바닥·벽·입구·가드가 닿기 직전까지.</summary>
    float Depth(OreView ore)
    {
        var tip = ore.TipLocal;
        float depth = Mathf.Min(oilDepth - clearance, ore.Length * (1f - ore.Design.tang) + 0.007f), radius = innerRadius - clearance;
        // 통보다 넓은 점은 입구 위에, 가드·손잡이는 수면 위에 남긴다
        void Limit(Vector3 point, bool fitting)
        {
            float room = tip.z - point.z - clearance;
            if (fitting) depth = Mathf.Min(depth, room);
            if (new Vector2(point.x - tip.x, point.y - tip.y).sqrMagnitude > radius * radius) depth = Mathf.Min(depth, room - rimHeight);
        }

        foreach (var point in ore.ShapePoints) Limit(point, false);
        var fittings = ore.ActiveFittings;
        if (fittings)
            foreach (var part in fittings.GetComponentsInChildren<MeshFilter>())
            {
                var toOre = ore.transform.worldToLocalMatrix * part.transform.localToWorldMatrix;
                foreach (var point in part.sharedMesh.vertices) Limit(toOre.MultiplyPoint3x4(point), true);
            }
        return Mathf.Max(0f, depth);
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

    void Splash(Vector3 point)
    {
        if (smoke) { smoke.transform.position = point; smoke.Play(true); }
        if (sfx && sizzle) sfx.PlayOneShot(sizzle, sizzleVolume);
    }
}
