using UnityEngine;

/// <summary>망치가 소재에 닿은 프레임의 반응: 금속음·불꽃·소재 떨림. 보너스 타격은 더 맑은 소리와 많은 불꽃에 왼손 집게 떨림을 더한다.</summary>
public class StrikeFeedback : MonoBehaviour
{
    [SerializeField] AudioSource sfx;
    [Tooltip("망치가 닿을 때 하나를 골라 재생")]
    [SerializeField] AudioClip[] clangs;
    [Tooltip("보너스 타격 때 대신 재생")]
    [SerializeField] AudioClip bonusClang;
    [SerializeField] StrikeSparks sparks;
    [Tooltip("보너스 타격의 불꽃 입자 수 배율")]
    [SerializeField, Min(1f)] float bonusSparks = 3f;
    [SerializeField] OreShake oreShake;
    [SerializeField] TongsRig tongs;

    public void Play(Vector3 at, float strength, bool bonus)
    {
        var clip = bonus ? bonusClang : clangs.Length > 0 ? clangs[Random.Range(0, clangs.Length)] : null;
        if (clip) sfx.PlayOneShot(clip, Mathf.Lerp(0.6f, 1f, strength));
        sparks.Play(at, strength, bonus ? bonusSparks : 1f);
        oreShake.Kick(strength);
        if (bonus) tongs.Shake();
    }
}
