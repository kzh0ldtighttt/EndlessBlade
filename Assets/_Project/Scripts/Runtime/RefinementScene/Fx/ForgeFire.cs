using UnityEngine;

/// <summary>남은 연료(ForgeFuel)를 화로 안 모습으로 보인다: 불꽃 입자의 양·크기, 불빛, 불 소리, 화구 안 장작마다 탄 정도(BurningLogs → 재질의 _Burn). 연료가 바닥나면 작은 불똥까지 모두 꺼지고 다시 넣으면 살아난다.</summary>
public class ForgeFire : MonoBehaviour
{
    [SerializeField] ForgeFuel fuel;
    [Tooltip("불꽃 입자 묶음(자식까지)")]
    [SerializeField] ParticleSystem flames;
    [Tooltip("불이 가장 약할 때의 불꽃 크기 배율(가장 셀 때 = 1)")]
    [SerializeField, Range(0.1f, 1f)] float weakSize = 0.45f;
    [SerializeField] LightFlicker glow;
    [Tooltip("불 소리")]
    [SerializeField] AudioSource sound;
    [Tooltip("불이 가장 셀 때 소리 크기")]
    [SerializeField, Range(0f, 1f)] float soundVolume = 1f;
    [Tooltip("소리가 속한 효과음 묶음(환경설정 볼륨)")]
    [SerializeField] SfxVolume sfx;
    [Tooltip("화구 안 장작(놓인 자리 = 쌓이는 순서대로 아래부터, 길이 = z). 재질은 BurningLog 셰이더")]
    [SerializeField] Transform[] logs;
    [Tooltip("시작할 때 들어 있는 장작이 한 차례마다 더 타 있는 정도(장작 1개 타는 시간 기준)")]
    [SerializeField, Range(0f, 1f)] float startSpread = 0.35f;
    [Tooltip("아래 장작이 다 탄 뒤 나머지가 내려앉는 빠르기(m/초)")]
    [SerializeField, Min(0.01f)] float settleSpeed = 0.15f;
    [Tooltip("장작을 넣거나 불이 꺼질 때 불꽃이 바뀌는 빠르기(1초에 바뀌는 세기)")]
    [SerializeField, Min(0.1f)] float fade = 0.8f;

    ParticleSystem[] _systems;
    float[] _rates, _sizes;
    bool[] _emits;     // 원래 뿜는 입자
    BurningLogs _burning;
    Pose[] _slots;     // 쌓이는 자리(이 오브젝트가 아니라 logs의 부모 기준)
    Renderer[] _logRenderers;
    MaterialPropertyBlock _look;
    static readonly int Burn = Shader.PropertyToID("_Burn"), Fire = Shader.PropertyToID("_Fire");
    float _level, _shown = -1f;

    void Awake()
    {
        _systems = flames.GetComponentsInChildren<ParticleSystem>(true);
        _rates = new float[_systems.Length];
        _sizes = new float[_systems.Length];
        _emits = new bool[_systems.Length];
        for (int i = 0; i < _systems.Length; i++)
        {
            _emits[i] = _systems[i].emission.enabled;
            _rates[i] = _systems[i].emission.rateOverTimeMultiplier;
            _sizes[i] = _systems[i].main.startSizeMultiplier;
        }
        _look = new MaterialPropertyBlock();
        _slots = new Pose[logs.Length];
        _logRenderers = new Renderer[logs.Length];
        for (int i = 0; i < logs.Length; i++)
        {
            _slots[i] = new Pose(logs[i].localPosition, logs[i].localRotation);
            _logRenderers[i] = logs[i].GetComponentInChildren<Renderer>(true);
        }
    }

    void Start()   // 연료를 채운(Awake) 뒤
    {
        _level = fuel.State.Flame;
        _burning = new BurningLogs(fuel.State.Logs, startSpread);
        foreach (var l in logs) l.gameObject.SetActive(false);
        for (int i = 0; i < _burning.Count; i++) Show(_burning.Id(i), _slots[i].position, _slots[i].rotation);
    }

    /// <summary>다음에 넣는 장작이 놓일 자리(월드).</summary>
    public Pose NextSlot
    {
        get
        {
            var s = _slots[Mathf.Min(_burning.Count, _slots.Length - 1)];
            var parent = logs[0].parent;
            return new Pose(parent.TransformPoint(s.position), parent.rotation * s.rotation);
        }
    }

    /// <summary>방금 연료로 더한 장작이 at에 떨어져 있음: 그 자세 그대로 타기 시작한다.</summary>
    public void Receive(Pose at)
    {
        _burning.Set(fuel.State.Logs);
        var parent = logs[0].parent;
        Show(_burning.Id(_burning.Count - 1), parent.InverseTransformPoint(at.position), Quaternion.Inverse(parent.rotation) * at.rotation);
    }

    void Show(int id, Vector3 position, Quaternion rotation)
    {
        logs[id].localPosition = position;
        logs[id].localRotation = rotation;
        logs[id].gameObject.SetActive(true);
    }

    void Update()
    {
        _level = Mathf.MoveTowards(_level, fuel.State.Flame, fade * Time.deltaTime);
        sound.volume = soundVolume * sfx.Volume * _level;   // SfxVolume이 정한 값을 불 세기에 맞춰 다시 정함
        glow.Scale = _level;
        ShowLogs();
        if (Mathf.Abs(_level - _shown) < 0.005f && (_level > 0f) == (_shown > 0f)) return;
        _shown = _level;
        float size = Mathf.Lerp(weakSize, 1f, _level);
        for (int i = 0; i < _systems.Length; i++)
        {
            var emission = _systems[i].emission;
            emission.enabled = _emits[i] && _level > 0f;   // 한꺼번에 뿜는 불똥(burst)은 양을 0으로 해도 계속 나옴
            emission.rateOverTimeMultiplier = _rates[i] * _level;
            var main = _systems[i].main;
            main.startSizeMultiplier = _sizes[i] * size;
        }
        if (_level <= 0f) flames.Clear(true);   // 떠 있던 불똥도 남기지 않음
    }

    /// <summary>장작마다 탄 정도를 재질에 주고, 다 탄 것은 치우고, 빈 아래 자리로 나머지를 내려앉힌다.</summary>
    void ShowLogs()
    {
        _burning.Set(fuel.State.Logs);
        for (int id = 0; id < logs.Length; id++)
        {
            int at = -1;
            for (int i = 0; i < _burning.Count; i++) if (_burning.Id(i) == id) at = i;
            if (at < 0) { if (logs[id].gameObject.activeSelf) logs[id].gameObject.SetActive(false); continue; }
            _look.SetFloat(Burn, _burning.Burnt(at));
            _look.SetFloat(Fire, _level);
            _logRenderers[id].SetPropertyBlock(_look);
            logs[id].localPosition = Vector3.MoveTowards(logs[id].localPosition, _slots[at].position, settleSpeed * Time.deltaTime);
        }
    }
}
