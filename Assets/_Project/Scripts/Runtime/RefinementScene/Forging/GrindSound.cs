using UnityEngine;

/// <summary>속도 따라가는 반복 효과음: 켜짐(touching)이고 속도 비율이 minRatio 이상일 때만 울리고, 끊기면 짧게 줄여 멈춘다.
/// 속도 비율(0~1)에 따라 음량·음높이가 함께 오른다. 연마음(칼날이 닿을 때)과 크랭크 회전음(돌 때 늘 켜짐) 둘 다 이 컴포넌트를 쓴다.</summary>
[RequireComponent(typeof(AudioSource))]
public class GrindSound : MonoBehaviour
{
    [Tooltip("이 속도 비율보다 느리면 닿아도 소리 없음(숫돌이 거의 멈춤)")]
    [SerializeField, Range(0f, 0.5f)] float minRatio = 0.03f;
    [Tooltip("가장 느릴 때(x)·최고 속도(y) 음량")]
    [SerializeField] Vector2 volume = new Vector2(0.15f, 0.8f);
    [Tooltip("가장 느릴 때(x)·최고 속도(y) 음높이")]
    [SerializeField] Vector2 pitch = new Vector2(0.75f, 1.15f);
    [Tooltip("닿거나 떨어질 때 음량이 바뀌는 시간(초). 짧을수록 접촉에 바로 맞음")]
    [SerializeField, Min(0.005f)] float fadeSeconds = 0.06f;

    AudioSource _source;
    float _level;

    void Awake()
    {
        _source = GetComponent<AudioSource>();
        _source.loop = true;
        _source.playOnAwake = false;
        _source.volume = 0f;
    }

    /// <summary>매 프레임: 칼날이 숫돌에 닿았는지와 숫돌 속도 비율.</summary>
    public void Set(bool touching, float ratio)
    {
        bool on = touching && ratio >= minRatio;
        float target = on ? Mathf.Lerp(volume.x, volume.y, ratio) : 0f;
        _level = Mathf.MoveTowards(_level, target, volume.y / fadeSeconds * Time.deltaTime);
        if (_level > 0f)
        {
            if (!_source.isPlaying) { _source.time = Random.Range(0f, _source.clip.length); _source.Play(); }
            _source.volume = _level * GameSettings.Sfx;   // 볼륨을 매 프레임 직접 정하므로 SfxVolume을 붙이지 않고 여기서 한 번 곱함
            _source.pitch = Mathf.Lerp(pitch.x, pitch.y, ratio);
        }
        else if (_source.isPlaying) _source.Stop();
    }

    /// <summary>재생 중(음량이 0보다 큼).</summary>
    public bool Playing => _source && _source.isPlaying;
}
