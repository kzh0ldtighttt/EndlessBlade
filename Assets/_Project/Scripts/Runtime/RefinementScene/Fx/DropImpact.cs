using System;
using System.Collections;
using UnityEngine;

public enum DropKind { Ore, Blade, Tongs, Hammer, Log }

/// <summary>손에서 놓은 물건을 착지 자리까지 떨어뜨리고, 닿는 순간 그 자리에서 물건에 맞는 소리를 한 번 낸 뒤 작은 반동으로 정착시킨다. 자리는 SetDownSpot, 언제 놓을지는 WorkMode가 정한다.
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

    /// <summary>item을 landing 자리로 떨어뜨려 정착까지. 끝나면 정확히 착지 자세에 있다.</summary>
    public IEnumerator Drop(Transform item, SetDownSpot.Landing landing, DropKind kind)
    {
        var rest = landing.pose;
        yield return PoseTween.Fall(item, rest.position, rest.rotation);
        var feel = Of(kind);
        feel.sound.transform.position = rest.position + rest.rotation * landing.bounds.center;
        feel.sound.Play();
        for (float k = 0f; k < 1f;)
        {
            yield return null;
            k = Mathf.Min(1f, k + Time.deltaTime / feel.seconds);
            var pose = LandingSettle.At(rest, landing.bounds, feel.hop, feel.tilt, k);
            item.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    Feel Of(DropKind kind)
    {
        switch (kind)
        {
            case DropKind.Ore: return ore;
            case DropKind.Blade: return blade;
            case DropKind.Tongs: return tongs;
            case DropKind.Hammer: return hammer;
            default: return log;
        }
    }
}
