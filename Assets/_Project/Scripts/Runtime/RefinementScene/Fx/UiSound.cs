using UnityEngine;

/// <summary>화면 조작 소리: 상점 클릭, 게시판 열기, 동작 불가(할 수 없는 입력이 들어온 순간). 언제 낼지는 부르는 쪽이 정한다. 환경설정 효과음 볼륨은 같은 오브젝트의 SfxVolume이 곱한다.</summary>
[RequireComponent(typeof(AudioSource), typeof(SfxVolume))]
public class UiSound : MonoBehaviour
{
    [SerializeField] AudioClip click;
    [SerializeField, Range(0f, 1f)] float clickVolume = 0.8f;
    [SerializeField] AudioClip board;
    [SerializeField, Range(0f, 1f)] float boardVolume = 0.8f;
    [Tooltip("동작 불가음")]
    [SerializeField] AudioClip cannot;
    [SerializeField, Range(0f, 1f)] float cannotVolume = 0.8f;

    AudioSource _source;

    void Awake() => _source = GetComponent<AudioSource>();

    public void Click() => _source.PlayOneShot(click, clickVolume);
    public void Board() => _source.PlayOneShot(board, boardVolume);
    public void Cannot() => _source.PlayOneShot(cannot, cannotVolume);
}
