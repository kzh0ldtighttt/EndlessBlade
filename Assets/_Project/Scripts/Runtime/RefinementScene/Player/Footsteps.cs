using UnityEngine;

/// <summary>발이 실제로 옮겨 간 수평 거리만큼 바닥 발소리를 낸다. 입력이 아니라 위치 변화를 재므로 시점 회전·장애물에 막힘·일시 정지에서는 나지 않고,
/// 걷는 방법(자유 이동·터치 걷기·작업 자리로 옮겨 서기)과 상관없이 같다. 볼륨은 같은 오브젝트의 SfxVolume이 곱한다.</summary>
[RequireComponent(typeof(AudioSource))]
public class Footsteps : MonoBehaviour
{
    [Tooltip("발 위치(플레이어)")]
    [SerializeField] Transform feet;
    [SerializeField] AudioClip[] steps;
    [Tooltip("한 걸음 거리(m)")]
    [SerializeField, Min(0.1f)] float stride = 0.75f;
    [Tooltip("이보다 느리면 멈춘 것으로 본다(m/초, 벽에 밀착한 떨림 제외)")]
    [SerializeField, Min(0f)] float minSpeed = 0.2f;
    [Tooltip("한 프레임에 이보다 멀리 가면 걸음이 아니라 순간 이동으로 본다(m)")]
    [SerializeField, Min(0.1f)] float maxStep = 0.5f;
    [SerializeField, Range(0f, 1f)] float volume = 0.5f;
    [Tooltip("걸음마다 소리 높이를 이만큼 무작위로 바꿈(±)")]
    [SerializeField, Range(0f, 0.3f)] float pitchJitter = 0.06f;

    AudioSource _source;
    Vector3 _last;
    float _walked;
    int _clip = -1;

    void Awake()
    {
        _source = GetComponent<AudioSource>();
        _last = feet.position;
        _walked = stride * 0.5f;
    }

    void LateUpdate()
    {
        var moved = feet.position - _last;
        _last = feet.position;
        if (Time.deltaTime <= 0f) return;
        moved.y = 0f;
        float d = moved.magnitude;
        if (d < minSpeed * Time.deltaTime || d > maxStep) { _walked = stride * 0.5f; return; }   // 멈췄다 걸으면 반 걸음 뒤 첫 발소리
        _walked += d;
        if (_walked < stride) return;
        _walked -= stride;
        Step();
    }

    void Step()
    {
        int i = Random.Range(0, _clip < 0 || steps.Length < 2 ? steps.Length : steps.Length - 1);
        if (_clip >= 0 && steps.Length > 1 && i >= _clip) i++;   // 바로 앞 소리는 건너뜀
        _clip = i;
        _source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        _source.PlayOneShot(steps[i], volume);
    }
}
