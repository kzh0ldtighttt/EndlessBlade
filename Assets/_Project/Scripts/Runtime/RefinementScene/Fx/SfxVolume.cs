using UnityEngine;

/// <summary>자식 AudioSource(불 소리 등) 볼륨을 슬라이더 하나로 조절한다. 각 AudioSource Volume에 곱하므로 소리끼리 비율은 유지. 플레이 중 바꾸면 바로 반영.
/// 환경설정 효과음 볼륨(GameSettings.Sfx)도 여기서 곱하므로, 이 컴포넌트가 있는 소리는 다른 곳에서 다시 곱하지 말 것.</summary>
public class SfxVolume : MonoBehaviour
{
    [Tooltip("이 오브젝트 아래 모든 효과음 볼륨 배율")]
    [SerializeField, Range(0f, 1f)] float volume = 1f;

    /// <summary>최종 배율(이 묶음 × 환경설정).</summary>
    public float Volume => volume * GameSettings.Sfx;

    AudioSource[] _sources;
    float[] _baseVolumes;

    void Awake()
    {
        _sources = GetComponentsInChildren<AudioSource>(true);
        _baseVolumes = new float[_sources.Length];
        for (int i = 0; i < _sources.Length; i++) _baseVolumes[i] = _sources[i].volume;
        Apply();
    }

    void OnEnable() => GameSettings.SfxChanged += Apply;
    void OnDisable() => GameSettings.SfxChanged -= Apply;

    // 편집 모드에선 _sources가 없어 아무것도 안 바꿈(프리팹 인스턴스 값 보존)
    void OnValidate() { if (_sources != null) Apply(); }

    void Apply()
    {
        for (int i = 0; i < _sources.Length; i++) _sources[i].volume = _baseVolumes[i] * Volume;
    }
}
