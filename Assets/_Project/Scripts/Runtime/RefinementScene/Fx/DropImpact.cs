using System;
using System.Collections;
using UnityEngine;

public enum DropKind { Ore, Blade, Tongs, Hammer, Log, Part }

/// <summary>손에서 놓은 물건을 정해진 길로 날려 보내고, 바닥에 닿는 순간 그 자리에서 물건에 맞는 소리를 한 번 낸 뒤 작은 반동으로 정착시킨다. 길과 자리는 SetDownSpot, 언제 놓을지는 HandDrop이 정한다.
/// 소리마다 AudioSource 하나(이 오브젝트 자식)라 여러 물건이 함께 떨어져도 끊기지 않고, 환경설정 볼륨은 이 오브젝트의 SfxVolume이 곱한다.</summary>
[RequireComponent(typeof(SfxVolume))]
public class DropImpact : MonoBehaviour
{
    [Serializable]
    public class Feel
    {
        [Tooltip("착지음(클립은 AudioSource에)")]
        public AudioSource sound;
        [Tooltip("튀는 높이 기준(m)")]
        [Min(0f)] public float hop = 0.015f;
        [Tooltip("긴 축 양 끝이 들썩이는 각도 기준(도)")]
        [Range(0f, 15f)] public float tilt = 4f;
        [Tooltip("닿은 뒤 가라앉기까지(초)")]
        [Min(0.05f)] public float seconds = 0.28f;
    }

    [Tooltip("원석처럼 덩어리인 광석")]
    [SerializeField] Feel ore;
    [Tooltip("길어진 소재·칼날·완성 검")]
    [SerializeField] Feel blade;
    [SerializeField] Feel tongs, hammer, log;
    [Tooltip("가드·핸들·보석")]
    [SerializeField] Feel part;

    /// <summary>item을 landing 자리로 날려 정착까지. 끝나면 정확히 착지 자세에 있다.</summary>
    public IEnumerator Drop(Transform item, SetDownSpot.Landing landing, DropKind kind)
    {
        var rest = landing.pose;
        for (float t = 0f; t < landing.flight.Seconds;)
        {
            yield return null;
            t += Time.deltaTime;
            var air = landing.flight.At(t);
            item.SetPositionAndRotation(air.position - air.rotation * landing.bounds.center, air.rotation);
        }
        item.SetPositionAndRotation(rest.position, rest.rotation);
        var feel = Of(kind);
        Knock(kind, rest.position + rest.rotation * landing.bounds.center);
        for (float k = 0f; k < 1f;)
        {
            yield return null;
            k = Mathf.Min(1f, k + Time.deltaTime / feel.seconds);
            var pose = LandingSettle.At(rest, landing.bounds, feel.hop, feel.tilt, k);
            item.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    /// <summary>at에서 물건이 닿는 소리만 한 번(손으로 내려놓거나 쌓인 것이 내려앉을 때).</summary>
    public void Knock(DropKind kind, Vector3 at, float volume = 1f)
    {
        var sound = Of(kind).sound;
        sound.transform.position = at;
        sound.PlayOneShot(sound.clip, volume);   // 여러 개가 잇달아 닿아도 앞 소리가 끊기지 않게
    }

    Feel Of(DropKind kind)
    {
        switch (kind)
        {
            case DropKind.Ore: return ore;
            case DropKind.Blade: return blade;
            case DropKind.Tongs: return tongs;
            case DropKind.Hammer: return hammer;
            case DropKind.Part: return part;
            default: return log;
        }
    }
}
