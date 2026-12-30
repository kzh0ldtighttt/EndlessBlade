using System;
using UnityEngine;

/// <summary>망치가 소재에 닿은 프레임의 반응: 금속음·불꽃·소재 떨림. 보너스 타격은 더 맑은 소리와 많은 불꽃(손·집게 떨림 없음),
/// 일반 타격은 더 주황빛 불꽃에 집게를 쥔 왼손만 짧고 약하게 떤다(집게는 소재에 문 채). 담금질 준비 타격은 진행도(clarity)만큼 일반음에서 맑은 소리로 섞여 간다.
/// 소리는 지금 치는 광석의 묶음에서 무작위로 고르되 바로 앞에 쓴 것은 피한다.</summary>
public class StrikeFeedback : MonoBehaviour
{
    /// <summary>광석 한 종류의 타격음.</summary>
    [Serializable]
    public class OreSounds
    {
        [Tooltip("일반 타격")]
        public AudioClip[] hits;
        [Tooltip("성공음(보너스 타격·담금질 준비 타격)")]
        public AudioClip[] bonuses;
        [NonSerialized] public int lastHit = -1, lastBonus = -1;
    }

    [SerializeField] AudioSource sfx;
    [Tooltip("광석별 타격음(순서 = OreSet의 광석 순서: 구리·은·금·적철석·자철석, 마지막은 손님 검)")]
    [SerializeField] OreSounds[] oreSounds;
    [Tooltip("집게로 문 재료를 모루에 올려 닿는 소리")]
    [SerializeField] AudioClip[] setDown = new AudioClip[0];
    [SerializeField, Range(0f, 1f)] float setDownVolume = 0.35f;
    [SerializeField] StrikeSparks sparks;
    [Tooltip("보너스 타격의 불꽃 입자 수 배율")]
    [SerializeField, Min(1f)] float bonusSparks = 3f;
    [Tooltip("일반 타격의 불똥 시작 색(수명별 색·재질 밝기는 프리팹 그대로 곱해짐). 보너스 타격은 프리팹 원래 색")]
    [SerializeField] Color hitSparkColor = new Color(1f, 0.32f, 0.08f);
    [Tooltip("집게를 쥔 왼손(일반 타격 때만 짧게 떪)")]
    [SerializeField] HandReach tongsHand;

    int _lastSetDown = -1;

    /// <summary>재료가 모루에 닿은 순간.</summary>
    public void SetDown() => Sound(setDown, ref _lastSetDown, setDownVolume);

    /// <param name="oreIndex">지금 치는 광석(OreSet 순서)</param>
    /// <param name="clarity">0~1 = 담금질 준비 타격의 맑기(일반음과 맑은 소리를 그 비율로 섞음), 음수 = 기존 판정(bonus)대로</param>
    public void Play(int oreIndex, Vector3 at, float strength, bool bonus, OreShake oreShake, float clarity = -1f)
    {
        float volume = Mathf.Lerp(0.6f, 1f, strength);
        float clear = clarity >= 0f ? clarity : bonus ? 1f : 0f;   // 성공음 비율
        var set = oreSounds[oreIndex];
        if (clear < 1f) Sound(set.hits, ref set.lastHit, volume * (1f - clear));
        if (clear > 0f) Sound(set.bonuses, ref set.lastBonus, volume * clear);
        sparks.Play(at, strength, bonus ? bonusSparks : 1f, bonus ? null : hitSparkColor);
        if (oreShake) oreShake.Kick(strength);
        if (!bonus && tongsHand) tongsHand.Jolt();
    }

    void Sound(AudioClip[] clips, ref int last, float volume)
    {
        if (clips.Length > 0) sfx.PlayOneShot(ClipPick.Next(clips, ref last), volume);
    }
}
