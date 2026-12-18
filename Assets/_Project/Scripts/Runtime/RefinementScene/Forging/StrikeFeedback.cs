using UnityEngine;

/// <summary>망치가 소재에 닿은 프레임의 반응: 금속음·불꽃·소재 떨림. 보너스 타격은 더 맑은 소리와 많은 불꽃(손·집게 떨림 없음),
/// 일반 타격은 집게를 쥔 왼손만 짧고 약하게 떤다(집게는 소재에 문 채).</summary>
public class StrikeFeedback : MonoBehaviour
{
    [SerializeField] AudioSource sfx;
    [Tooltip("망치가 닿을 때 하나를 골라 재생")]
    [SerializeField] AudioClip[] clangs;
    [Tooltip("보너스 타격·담금질 준비 완료 때 재생하는 맑은 소리")]
    [SerializeField] AudioClip bonusClang;
    [SerializeField] StrikeSparks sparks;
    [Tooltip("보너스 타격의 불꽃 입자 수 배율")]
    [SerializeField, Min(1f)] float bonusSparks = 3f;
    [Tooltip("집게를 쥔 왼손(일반 타격 때만 짧게 떪)")]
    [SerializeField] HandReach tongsHand;

    public void Play(Vector3 at, float strength, bool bonus, OreShake oreShake)
    {
        var clip = bonus ? bonusClang : clangs.Length > 0 ? clangs[Random.Range(0, clangs.Length)] : null;
        if (clip) sfx.PlayOneShot(clip, Mathf.Lerp(0.6f, 1f, strength));
        sparks.Play(at, strength, bonus ? bonusSparks : 1f);
        if (oreShake) oreShake.Kick(strength);
        if (!bonus && tongsHand) tongsHand.Jolt();
    }

    /// <summary>맑은 소리만 한 번(담금질 준비 완료).</summary>
    public void Chime()
    {
        if (bonusClang) sfx.PlayOneShot(bonusClang);
    }
}
