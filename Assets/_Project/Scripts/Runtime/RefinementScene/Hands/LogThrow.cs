using System.Collections;
using UnityEngine;

/// <summary>장작을 화구에 던져 넣는 움직임. 손에 든 자리에서 놓는 자리(gate)까지 밀며 빨라지고, 그 속도 그대로 손을 떠나 ForgeLogs가 고른 자리에 떨어진다.
/// 플레이어(LogCarry, 정면)와 조수(SidePort, 옆 투입구)가 함께 쓴다. 화구 기준점으로 셈하므로 화로를 옮겨도 길이 화로를 따라간다.</summary>
public class LogThrow : MonoBehaviour
{
    [SerializeField] ForgeLogs hearth;
    [Tooltip("장작이 화구에 떨어지는 소리")]
    [SerializeField] DropImpact drops;
    [Tooltip("날아가는 동안의 중력(m/s²). 클수록 빨리 떨어지고, 그만큼 수평으로도 빨라짐")]
    [SerializeField, Min(1f)] float gravity = 9.8f;
    [Tooltip("밀어 내는 시간의 범위(초). 이 안에서 거리에 맞춰 고르게 빨라짐(빠르게 떠날 때는 더 짧아질 수 있음)")]
    [SerializeField] Vector2 pushSeconds = new Vector2(0.3f, 0.6f);

    public float LogLength => hearth.LogLength;
    public float LogRadius => hearth.LogRadius;

    /// <summary>gate(월드)에서 떠날 길을 정한다. straight = 떠난 방향 그대로 가야 하는 거리(m).</summary>
    public LogToss Aim(Pose gate, float straight, out LogHeap.Lying spot) => hearth.Aim(gate, gravity, straight, out spot);

    /// <summary>떠나는 순간의 속도(월드).</summary>
    public Vector3 Velocity(in LogToss toss) => hearth.ToWorld(toss.Velocity);

    /// <summary>log를 지금 자리에서 놓는 자리까지 밀어 낸다. 끝나는 순간의 속도가 날아가기 시작하는 속도와 같다.</summary>
    public IEnumerator Push(Transform log, LogToss toss)
    {
        var from = hearth.ToHearth(new Pose(log.position, log.rotation));
        float natural = 2f * Vector3.Distance(from.position, toss.from.position) / Mathf.Max(0.1f, toss.Velocity.magnitude);
        float seconds = Mathf.Max(0.01f, Mathf.Min(Mathf.Clamp(natural, pushSeconds.x, pushSeconds.y), natural * 1.5f));   // 1.5배보다 길면 뒤로 물러났다 나감
        for (float k = 0f; k < 1f;)
        {
            yield return null;
            k = Mathf.Min(1f, k + Time.deltaTime / seconds);
            Put(log, new Pose(LogToss.Push(from.position, toss.from.position, toss.Velocity, seconds, k), Quaternion.Slerp(from.rotation, toss.from.rotation, Mathf.SmoothStep(0f, 1f, k * 1.25f))));
        }
    }

    /// <summary>손을 떠난 log를 끝까지 날린 뒤 숨기고 landed(연료 더하기)를 부르며, 그 자리에서 타기 시작하게 한다.</summary>
    public IEnumerator Fly(Transform log, LogToss toss, LogHeap.Lying spot, System.Action landed)
    {
        for (float k = 0f; k < 1f;)
        {
            yield return null;
            k = Mathf.Min(1f, k + Time.deltaTime / toss.seconds);
            Put(log, toss.At(k));
        }
        log.gameObject.SetActive(false);
        landed();
        hearth.Receive(spot, toss.to);
        drops.Knock(DropKind.Log, log.position);
    }

    void Put(Transform log, Pose hearthPose)
    {
        var at = hearth.ToWorld(hearthPose);
        log.SetPositionAndRotation(at.position, at.rotation);
    }
}
