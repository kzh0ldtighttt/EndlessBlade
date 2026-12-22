using System;
using UnityEngine;

/// <summary>파츠가 결합될 때 그 파츠의 재질(PartDefinition.attachSound)에 맞는 소리를 재생한다. 비금속 파츠에 금속 소리를 내지 않는다.</summary>
[RequireComponent(typeof(AudioSource))]
public class AttachSound : MonoBehaviour
{
    [Serializable] public class Set { public PartSound kind; public AudioClip[] clips; }

    [SerializeField] PartPlacementController placement;
    [SerializeField] Set[] sets;
    [SerializeField, Range(0f, 0.3f)] float pitchJitter = 0.08f;
    [SerializeField, Range(0f, 1f)] float volume = 0.8f;
    AudioSource _src;

    void Awake() { _src = GetComponent<AudioSource>(); _src.playOnAwake = false; _src.spatialBlend = 0f; }
    void OnEnable() { if (placement) placement.Placed += Play; }
    void OnDisable() { if (placement) placement.Placed -= Play; }

    /// <summary>부착이 확정된 파츠의 소리를 한 번 재생한다(조립 씬 = Placed, 재련 씬 조립대 = 직접 호출).</summary>
    public void Play(PartDefinition part)
    {
        if (part == null || part.attachSound == PartSound.None) return;
        foreach (var s in sets)
        {
            if (s.kind != part.attachSound || s.clips == null || s.clips.Length == 0) continue;
            _src.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _src.PlayOneShot(s.clips[UnityEngine.Random.Range(0, s.clips.Length)], volume);
            return;
        }
    }
}
