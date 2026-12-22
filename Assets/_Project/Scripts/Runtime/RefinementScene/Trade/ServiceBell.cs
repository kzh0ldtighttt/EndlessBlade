using System.Collections;
using UnityEngine;

/// <summary>창구 호출 종: Ring()마다 버튼이 눌렸다 돌아오고 종 위치에서 한 번 울린다. 거래와는 무관하고, 누가 눌렀는지도 모른다.
/// 볼륨은 창구(부모)의 SfxVolume이 곱한다.</summary>
[RequireComponent(typeof(AudioSource))]
public class ServiceBell : MonoBehaviour
{
    [Tooltip("조준 판정(종만 감싼 콜라이더, 창구 판정과 별개)")]
    [SerializeField] Collider touch;
    [Tooltip("눌리는 버튼")]
    [SerializeField] Transform button;
    [Tooltip("눌리는 깊이(버튼 부모 로컬)")]
    [SerializeField, Min(0f)] float travel = 0.01f;
    [SerializeField, Min(0.01f)] float pressSeconds = 0.05f;
    [SerializeField, Min(0.01f)] float returnSeconds = 0.16f;
    [SerializeField] AudioClip ding;
    [SerializeField, Range(0f, 1f)] float volume = 0.8f;

    AudioSource _source;
    Vector3 _rest;
    bool _moving;

    public Collider Touch => touch;

    void Awake()
    {
        _source = GetComponent<AudioSource>();
        _rest = button.localPosition;
    }

    /// <summary>종을 한 번 누른다. 버튼이 돌아오기 전에 또 누르면 무시.</summary>
    public void Ring()
    {
        if (!_moving) StartCoroutine(Press());
    }

    IEnumerator Press()
    {
        _moving = true;
        yield return Slide(0f, travel, pressSeconds);
        _source.PlayOneShot(ding, volume);
        yield return Slide(travel, 0f, returnSeconds);
        _moving = false;
    }

    IEnumerator Slide(float from, float to, float seconds)
    {
        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / seconds);
            button.localPosition = _rest + Vector3.down * Mathf.Lerp(from, to, t);
            yield return null;
        }
    }
}
