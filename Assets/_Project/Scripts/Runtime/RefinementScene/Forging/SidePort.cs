using UnityEngine;

/// <summary>화로 옆벽의 조수용 장작 투입구 하나와 그 덮개. 평소 닫혀 있고 Open~Close 사이에만 열린다. 장작이 지나가는 동안(Begin~End)은 닫으라고 해도 다 지나간 뒤에 닫힌다.
/// 덮개는 본체와 따로인 부품이라 경첩(lid)만 돈다. 여는 순간과 다 닫힌 순간에 소리를 낸다(변주 중 무작위).</summary>
public class SidePort : MonoBehaviour
{
    [Tooltip("덮개 경첩(로컬 y축으로 돎). 닫힌 자세로 둘 것")]
    [SerializeField] Transform lid;
    [Tooltip("다 열렸을 때 경첩이 도는 각도(도)")]
    [SerializeField, Range(-170f, 170f)] float openAngle = 105f;
    [SerializeField, Min(0.05f)] float seconds = 0.35f;
    [Tooltip("장작을 놓는 자세(투입구 바깥, +z = 화구 안쪽 = 장작 길이 방향)")]
    [SerializeField] Transform gate;
    [Tooltip("조수가 설 자리")]
    [SerializeField] Transform stand;
    [Tooltip("놓는 자리에서 옆벽 안쪽 면까지(m). 장작 꼬리가 여기를 지날 때까지 돌지 않음")]
    [SerializeField, Min(0f)] float throughWall = 0.35f;
    [SerializeField] AudioSource sfx;
    [SerializeField] AudioClip[] open, close;
    [SerializeField, Range(0f, 1f)] float volume = 0.6f;

    Quaternion _shut;
    float _turn;   // 0 = 닫힘, 1 = 다 열림
    bool _wanted;
    int _passing, _lastOpen = -1, _lastClose = -1;

    public Pose Gate => new Pose(gate.position, gate.rotation);
    public Vector3 Stand => stand.position;
    /// <summary>손으로 여닫을 때 보는 점.</summary>
    public Vector3 LidPoint => lid.position;
    public float ThroughWall => throughWall;
    public bool IsOpen => _turn >= 1f;
    /// <summary>열어 둔 채임(아직 닫으라고 하지 않음).</summary>
    public bool Held => _wanted;

    void Awake() => _shut = lid.localRotation;

    public void Open() => _wanted = true;
    public void Close() => _wanted = false;
    /// <summary>장작이 지나가기 시작함·다 지나감.</summary>
    public void Begin() => _passing++;
    public void End() => _passing--;

    void Update()
    {
        float to = _wanted || _passing > 0 ? 1f : 0f;
        if (_turn == to || Time.deltaTime <= 0f) return;   // 멈춘 동안 여는 소리가 되풀이되지 않게
        if (_turn == 0f) sfx.PlayOneShot(ClipPick.Next(open, ref _lastOpen), volume);
        _turn = Mathf.MoveTowards(_turn, to, Time.deltaTime / seconds);
        lid.localRotation = _shut * Quaternion.Euler(0f, openAngle * Mathf.SmoothStep(0f, 1f, _turn), 0f);
        if (_turn == 0f) sfx.PlayOneShot(ClipPick.Next(close, ref _lastClose), volume);
    }
}
