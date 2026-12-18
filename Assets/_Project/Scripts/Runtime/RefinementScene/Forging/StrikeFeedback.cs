using UnityEngine;

/// <summary>망치가 소재에 닿은 프레임의 반응: 금속음·불꽃·소재 떨림. 보너스 타격은 더 맑은 소리와 많은 불꽃(손·집게 떨림 없음),
/// 일반 타격은 집게를 쥔 왼손만 짧고 약하게 떤다(집게는 소재에 문 채). 담금질 준비 타격은 진행도(clarity)만큼 일반음에서 맑은 소리로 섞여 간다.</summary>
public class StrikeFeedback : MonoBehaviour
{
    [SerializeField] AudioSource sfx;
    [Tooltip("망치가 닿을 때 하나를 골라 재생")]
    [SerializeField] AudioClip[] clangs;
    [Tooltip("보너스 타격·담금질 준비 마지막 타격의 맑은 소리")]
    [SerializeField] AudioClip bonusClang;
    [SerializeField] StrikeSparks sparks;
    [Tooltip("보너스 타격의 불꽃 입자 수 배율")]
    [SerializeField, Min(1f)] float bonusSparks = 3f;
    [Tooltip("집게를 쥔 왼손(일반 타격 때만 짧게 떪)")]
    [SerializeField] HandReach tongsHand;

    /// <param name="clarity">0~1 = 담금질 준비 타격의 맑기(일반음과 맑은 소리를 그 비율로 섞음), 음수 = 기존 판정(bonus)대로</param>
    public void Play(Vector3 at, float strength, bool bonus, OreShake oreShake, float clarity = -1f)
    {
        float volume = Mathf.Lerp(0.6f, 1f, strength);
        var clang = clangs.Length > 0 ? clangs[Random.Range(0, clangs.Length)] : null;
        if (clarity >= 0f)
        {
            if (clang && clarity < 1f) sfx.PlayOneShot(clang, volume * (1f - clarity));
            if (bonusClang && clarity > 0f) sfx.PlayOneShot(bonusClang, volume * clarity);
        }
        else
        {
            var clip = bonus ? bonusClang : clang;
            if (clip) sfx.PlayOneShot(clip, volume);
        }
        sparks.Play(at, strength, bonus ? bonusSparks : 1f);
        if (oreShake) oreShake.Kick(strength);
        if (!bonus && tongsHand) tongsHand.Jolt();
    }
}
