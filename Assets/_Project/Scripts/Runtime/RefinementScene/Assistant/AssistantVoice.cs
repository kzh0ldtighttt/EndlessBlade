using UnityEngine;

/// <summary>조수 목소리(조수 위치의 3D AudioSource 하나). 행동·상태가 바뀌는 순간 해당 대사를 한 번 재생하고, 앞 대사가 끝나기 전이면 끝난 뒤 이어서 튼다(겹치지 않음).
/// 대사가 콧노래보다 우선(콧노래는 끊음). 평소 대기 중에는 humInterval마다 humChance 확률로 콧노래 두 소절 중 하나를 같은 확률로 골라 한 번 튼다.
/// 작업 모드 나가기 질문: 조수가 구경하던 작업을 마치기 전에 나오면. 그 작업에서 완료 대사가 나왔거나 작업 목표(형태 완성·담금질 준비·담금질·연마 완료)에 닿았으면 묻지 않는다.
/// 가공 완료 대사는 ForgingController의 실제 가공 이벤트에서만 나와 테스트 단축키로 상태만 바꿀 때는 나오지 않는다. 볼륨은 효과음 볼륨(SfxVolume)을 곱한다.</summary>
[RequireComponent(typeof(AudioSource))]
public class AssistantVoice : MonoBehaviour
{
    [SerializeField] AssistantWalker walker;
    [SerializeField] AssistantPinch pinch;
    [SerializeField] AssistantTease tease;
    [SerializeField] AssistantWatch watch;
    [SerializeField] ForgingController forging;
    [SerializeField] WorkMode work;
    [Tooltip("모루(1차 형태 완성 대사는 여기서 구경할 때만)")]
    [SerializeField] WorkStation anvil;
    [Tooltip("효과음 볼륨 배율(Fx). 비우면 1")]
    [SerializeField] SfxVolume sfxVolume;
    [SerializeField, Range(0f, 1f)] float volume = 1f;
    [Header("대사")]
    [Tooltip("볼을 처음 꼬집는 순간 둘 중 하나")]
    [SerializeField] AudioClip[] pinched;
    [Tooltip("볼을 놓고 화난 표정")]
    [SerializeField] AudioClip angry;
    [Tooltip("들킨 메롱 뒤 놀란 표정")]
    [SerializeField] AudioClip startled;
    [Tooltip("구경하던 작업을 마치기 전에 작업 모드에서 나옴")]
    [SerializeField] AudioClip leftEarly;
    [Tooltip("모루 구경 중 1차 형태 가공 완료")]
    [SerializeField] AudioClip shaped;
    [Tooltip("진열대에 놓아 최종 완료(조수가 nearDistance 안일 때)")]
    [SerializeField] AudioClip completed;
    [SerializeField, Min(0.5f)] float nearDistance = 5f;
    [Header("콧노래")]
    [SerializeField] AudioClip[] hums;
    [Tooltip("콧노래를 할지 뽑는 간격(초, 최소·최대 사이 무작위)")]
    [SerializeField] Vector2 humInterval = new Vector2(15f, 35f);
    [SerializeField, Range(0f, 1f)] float humChance = 0.5f;

    AudioSource _source;
    AudioClip _queued;
    bool _humming, _working, _watched, _spoke;   // _spoke: 이번 작업에서 완료 대사가 나옴
    float _humLeft;
    bool _wasShaped, _wasReady;
    int _durability;
    float _grind;

    void Awake()
    {
        _source = GetComponent<AudioSource>();
        _source.playOnAwake = false;
        _humLeft = Random.Range(humInterval.x, humInterval.y);
    }

    void OnEnable() { forging.Shaped += OnShaped; forging.Completed += OnCompleted; }
    void OnDisable() { forging.Shaped -= OnShaped; forging.Completed -= OnCompleted; }

    public void Pinched() { if (pinched.Length > 0) Say(pinched[Random.Range(0, pinched.Length)]); }
    public void Angry() => Say(angry);
    public void Startled() => Say(startled);

    void OnShaped()
    {
        if (!watch.Watching || !work.Working || !anvil || forging.Station != anvil.Stand) return;
        _spoke = true;
        Say(shaped);
    }

    void OnCompleted()
    {
        if ((walker.Feet - walker.Viewer.position).sqrMagnitude <= nearDistance * nearDistance) Say(completed);
    }

    /// <summary>대사: 콧노래는 끊고, 다른 대사가 나오는 중이면 끝난 뒤 이어서.</summary>
    void Say(AudioClip clip)
    {
        if (!clip) return;
        if (_source.isPlaying && !_humming) { _queued = clip; return; }
        Play(clip, false);
    }

    void Play(AudioClip clip, bool hum)
    {
        _source.Stop();
        _source.clip = clip;
        _source.Play();
        _humming = hum;
    }

    void Update()
    {
        _source.volume = volume * (sfxVolume ? sfxVolume.Volume : GameSettings.Sfx);   // 말하는 중에 환경설정을 바꿔도 바로
        if (_queued && !_source.isPlaying) { var next = _queued; _queued = null; Play(next, false); }
        TrackWork();
        if (_source.isPlaying || hums.Length == 0 || !walker.Idle || pinch.Running || tease.Teasing || tease.Fleeing || watch.Watching) return;
        if ((_humLeft -= Time.deltaTime) > 0f) return;
        _humLeft = Random.Range(humInterval.x, humInterval.y);
        if (Random.value < humChance) Play(hums[Random.Range(0, hums.Length)], true);
    }

    /// <summary>작업 모드 들어감·나옴: 들어갈 때 진행 상태를 기억하고, 구경 중 목표에 닿기 전에 나오면 묻는다.</summary>
    void TrackWork()
    {
        bool working = work.Working;
        if (working && !_working)
        {
            var s = forging.Session;
            _wasShaped = s.IsShaped; _wasReady = s.QuenchReady; _durability = s.Durability; _grind = s.Grind;
            _spoke = false;
        }
        else if (!working && _working && _watched && !_spoke && !ReachedGoal()) Say(leftEarly);
        _watched = working && watch.Watching;   // 구경 자리를 떠나는 프레임(같은 프레임에 Watching이 꺼짐) 전 값을 씀
        _working = working;
    }

    bool ReachedGoal()
    {
        var s = forging.Session;
        return (s.IsShaped && !_wasShaped) || (s.QuenchReady && !_wasReady) || s.Durability > _durability || (s.Grind >= 1f && _grind < 1f);
    }
}
