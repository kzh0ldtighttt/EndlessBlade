using System;
using System.Collections;
using UnityEngine;

/// <summary>기름 담금질 통(CoalBarrel). 집게로 든 칼날을 통 위로 옮겨 칼끝부터 비스듬히 담그고, 다 식으면 꺼낸다(PoseTween 재사용, 일시 정지 땐 멈춤).
/// 칼끝이 기름 수면(별도 오브젝트)에 닿는 순간 잔물결·연기·치익 소리를 한 번 낸다.</summary>
public class QuenchBarrel : MonoBehaviour
{
    [Tooltip("통 터치 콜라이더")]
    [SerializeField] Collider touch;
    [Tooltip("기름 수면(별도 오브젝트). 원점 = 수면 가운데")]
    [SerializeField] Transform oil;
    [SerializeField] ParticleSystem ripple;
    [SerializeField] ParticleSystem smoke;
    [SerializeField] AudioSource sfx;
    [SerializeField] AudioClip sizzle;
    [Tooltip("칼날이 수직에서 기운 각도(도). 손잡이 쪽이 플레이어 쪽")]
    [SerializeField, Range(0f, 80f)] float tilt = 15f;
    [Tooltip("담그기 전 칼끝을 수면 위로 띄울 높이(m)")]
    [SerializeField, Min(0f)] float hover = 0.12f;
    [Tooltip("칼끝이 수면 아래로 들어가는 깊이(m, 통 바닥보다 얕게)")]
    [SerializeField, Min(0f)] float depth = 0.35f;
    [Tooltip("칼끝을 수면 가운데에서 플레이어 반대쪽으로 둘 거리(m). 비스듬한 칼날이 통 벽에 닿지 않게")]
    [SerializeField] float tipOffset = 0.05f;
    [Tooltip("통 위로 옮기는 시간(초)")]
    [SerializeField, Min(0.05f)] float moveSeconds = 0.6f;
    [Tooltip("수면에 닿은 뒤 깊이까지 담그는 시간(초)")]
    [SerializeField, Min(0.05f)] float dipSeconds = 0.7f;

    public Collider Touch => touch;
    /// <summary>기름 수면 가운데(월드).</summary>
    public Vector3 Surface => oil.position;

    /// <summary>ore를 칼끝부터 담근다. 수면에 닿는 순간 onSurface, cooled()가 참이 되면 꺼낸다.</summary>
    public IEnumerator Dip(OreView ore, Transform viewer, Action onSurface, Func<bool> cooled)
    {
        var t = ore.transform;
        var away = Vector3.ProjectOnPlane(oil.position - viewer.position, Vector3.up);
        away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
        var tipDir = Quaternion.AngleAxis(tilt, Vector3.Cross(Vector3.down, away)) * Vector3.down;   // 아래에서 플레이어 반대쪽으로 기움
        var rot = Quaternion.LookRotation(tipDir, away);
        var tip = rot * ore.TipLocal;
        Vector3 At(float height) => oil.position + away * tipOffset + Vector3.up * height - tip;
        yield return PoseTween.Move(t, At(hover), rot, moveSeconds, 0.08f);
        yield return PoseTween.Move(t, At(0f), rot, dipSeconds * 0.3f, 0f);
        Splash(oil.position + away * tipOffset);
        onSurface();
        yield return PoseTween.Move(t, At(-depth), rot, dipSeconds, 0f);
        while (!cooled()) yield return null;
        yield return PoseTween.Move(t, At(hover), rot, dipSeconds, 0f);
    }

    void Splash(Vector3 point)
    {
        if (ripple) { ripple.transform.position = point + Vector3.up * 0.01f;   // 수면 원판 윗면(두께 0.005) 위 ripple.Play(true); }
        if (smoke) { smoke.transform.position = point; smoke.Play(true); }
        if (sfx && sizzle) sfx.PlayOneShot(sizzle);
    }
}
