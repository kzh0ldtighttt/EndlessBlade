using UnityEngine;

/// <summary>조수가 일하는 소리(조수 몸에서 남): 파츠를 줍는 순간, 트레이에 내려놓는 순간, 도구를 집고 거치대에 거는 순간(변주 중 무작위), 보충 값을 치른 순간. 언제 낼지는 부르는 쪽이 정하고, 효과음 볼륨은 같은 오브젝트의 SfxVolume이 곱한다.</summary>
[RequireComponent(typeof(AudioSource), typeof(SfxVolume))]
public class AssistantSound : MonoBehaviour
{
    [Tooltip("금속 파츠(가드·핸들)를 줍는 소리")]
    [SerializeField] AudioClip pickMetal;
    [Tooltip("금속 파츠를 트레이에 놓는 소리")]
    [SerializeField] AudioClip placeMetal;
    [SerializeField] AudioClip pickGem, placeGem;
    [SerializeField, Range(0f, 1f)] float handleVolume = 0.7f;
    [Tooltip("집게·망치를 집는 소리")]
    [SerializeField] AudioClip[] pickTool;
    [SerializeField, Range(0f, 1f)] float pickToolVolume = 0.5f;
    [Tooltip("집게·망치를 거치대에 거는 소리")]
    [SerializeField] AudioClip[] stowTongs, stowHammer;
    [SerializeField, Range(0f, 1f)] float stowVolume = 0.25f;
    [Tooltip("보충 결제음(상점 결제음과 같은 소리)")]
    [SerializeField] AudioClip pay;
    [SerializeField, Range(0f, 1f)] float payVolume = 0.8f;

    AudioSource _source;
    int _lastPick = -1, _lastTongs = -1, _lastHammer = -1;

    void Awake() => _source = GetComponent<AudioSource>();

    public void Pick(PartDefinition part) => _source.PlayOneShot(IsGem(part) ? pickGem : pickMetal, handleVolume);
    public void Place(PartDefinition part) => _source.PlayOneShot(IsGem(part) ? placeGem : placeMetal, handleVolume);
    public void PickTool() => _source.PlayOneShot(ClipPick.Next(pickTool, ref _lastPick), pickToolVolume);
    public void StowTongs() => _source.PlayOneShot(ClipPick.Next(stowTongs, ref _lastTongs), stowVolume);
    public void StowHammer() => _source.PlayOneShot(ClipPick.Next(stowHammer, ref _lastHammer), stowVolume);
    public void Pay() => _source.PlayOneShot(pay, payVolume);

    static bool IsGem(PartDefinition part) => part.slot == PartSlot.Ornament;
}
