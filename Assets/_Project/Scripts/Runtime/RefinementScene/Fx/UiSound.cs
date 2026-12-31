using UnityEngine;

/// <summary>화면 조작 소리: 상점 클릭·결제, 게시판 열기와 상점 여닫기, 동작 불가(할 수 없는 입력이 들어온 순간), 금속 소품 재질 바꾸기. 언제 낼지는 부르는 쪽이 정한다. 환경설정 효과음 볼륨은 같은 오브젝트의 SfxVolume이 곱한다.</summary>
[RequireComponent(typeof(AudioSource), typeof(SfxVolume))]
public class UiSound : MonoBehaviour
{
    [SerializeField] AudioClip click;
    [SerializeField, Range(0f, 1f)] float clickVolume = 0.8f;
    [Tooltip("구매 결제음(판매 정산과 같은 소리)")]
    [SerializeField] AudioClip pay;
    [SerializeField, Range(0f, 1f)] float payVolume = 0.8f;
    [Tooltip("게시판 열기, 상점 여닫기")]
    [SerializeField] AudioClip board;
    [SerializeField, Range(0f, 1f)] float boardVolume = 0.8f;
    [Tooltip("동작 불가음")]
    [SerializeField] AudioClip cannot;
    [SerializeField, Range(0f, 1f)] float cannotVolume = 0.8f;

    [Tooltip("금속 소품 재질 단계 바꾸기(번갈아)")]
    [SerializeField] AudioClip[] metal = new AudioClip[0];
    [SerializeField, Range(0f, 1f)] float metalVolume = 0.6f;

    AudioSource _source;
    int _lastMetal = -1;

    void Awake() => _source = GetComponent<AudioSource>();

    public void Click() => _source.PlayOneShot(click, clickVolume);
    public void Pay() => _source.PlayOneShot(pay, payVolume);
    public void Board() => _source.PlayOneShot(board, boardVolume);
    public void Cannot() => _source.PlayOneShot(cannot, cannotVolume);
    public void Metal() { if (metal.Length > 0) _source.PlayOneShot(ClipPick.Next(metal, ref _lastMetal), metalVolume); }
}
