using UnityEngine;

/// <summary>조수 정면 대기 그림 위에 표정을 겹친다. 표정은 holdSeconds 사이 무작위 시간마다 무작위로 바뀌고(이동과 따로 돎),
/// 정면 대기 프레임이 보일 때만 그 프레임의 얼굴 자리에 표시한다(자리 = Tools/CharacterFrames/walk_frames.py 출력).
/// Override(메롱·볼 꼬집기)가 걸려 있는 동안은 무작위 표정이 멈추고 그 그림만 보인다(판 크기·위치도 그 그림에 맞춤).</summary>
public class AssistantFace : MonoBehaviour
{
    [Tooltip("표정 판(앞면 그림 Quad의 자식)")]
    [SerializeField] MeshRenderer face;
    [Tooltip("무작위 대기 표정. 비운 칸 = 기본 얼굴(정면 대기 그림 그대로, 표정 판 숨김)")]
    [SerializeField] Texture2D[] expressions;
    [Tooltip("정면 대기 프레임별 얼굴 가운데(그림 가운데 기준 비율, 위 +)")]
    [SerializeField] Vector2[] centers = { new Vector2(-0.0463f, 0.3455f), new Vector2(-0.0459f, 0.3488f) };
    [Tooltip("얼굴 판 크기(그림 크기 비율)")]
    [SerializeField] Vector2 size = new Vector2(0.176f, 0.1043f);
    [Tooltip("표정 하나를 유지하는 시간(초, 최소·최대)")]
    [SerializeField] Vector2 holdSeconds = new Vector2(3f, 10f);

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    readonly System.Random _rng = new System.Random();
    MaterialPropertyBlock _block;
    float _left;
    int _current = -1, _frame = -2;
    Texture2D _override, _shown;
    Vector2 _overrideSize, _overrideShift;
    float _overrideLeft;   // OverrideFor 남은 시간(0 = 풀 때까지)

    /// <summary>메롱·꼬집기·화남·놀람처럼 무작위 표정 대신 정해진 그림이 걸려 있음.</summary>
    public bool Overridden => _override;
    public Texture2D Current => _override ? _override : _current >= 0 ? expressions[_current] : null;
    /// <summary>표정 판 기본 크기(앞면 그림 크기 비율).</summary>
    public Vector2 Size => size;
    public bool Visible => face.enabled;
    /// <summary>표정 판 한가운데(월드).</summary>
    public Vector3 Center => face.transform.position;

    /// <summary>무작위 표정 대신 tex를 띄운다. plateSize = 판 크기(앞면 그림 비율), shift = 기본 얼굴 자리에서 판 가운데를 옮길 양(같은 비율, 위 +).</summary>
    public void Override(Texture2D tex, Vector2 plateSize, Vector2 shift)
    {
        _override = tex;
        _overrideLeft = 0f;
        _overrideSize = plateSize;
        _overrideShift = shift;
        SetTexture(tex);
        Place();
    }

    /// <summary>tex를 기본 판 크기로 seconds초 동안 띄운 뒤 무작위 대기 표정으로 돌아간다(그동안 무작위 표정이 덮지 않음).</summary>
    public void OverrideFor(Texture2D tex, float seconds)
    {
        Override(tex, size, Vector2.zero);
        _overrideLeft = Mathf.Max(0.01f, seconds);
    }

    public void ClearOverride()
    {
        if (!_override) return;
        _override = null;
        _overrideLeft = 0f;
        SetTexture(_current >= 0 ? expressions[_current] : null);
        Place();
    }

    /// <summary>지금 판 위의 그림 점(uv: 왼쪽 위 0,0 ~ 오른쪽 아래 1,1)의 월드 위치.</summary>
    public Vector3 PlatePoint(Vector2 uv) => face.transform.TransformPoint(new Vector3(uv.x - 0.5f, 0.5f - uv.y, 0f));

    void Awake()
    {
        _block = new MaterialPropertyBlock();
        face.transform.localScale = new Vector3(size.x, size.y, 1f);
        face.enabled = false;
        Next();
    }

    void Update()
    {
        if (_override) { if (_overrideLeft > 0f && (_overrideLeft -= Time.deltaTime) <= 0f) ClearOverride(); }
        else if ((_left -= Time.deltaTime) <= 0f) Next();
    }

    /// <summary>정면 대기 프레임 번호(0부터), 보이지 않으면 -1.</summary>
    public void Show(int idleFrame)
    {
        if (idleFrame == _frame) return;
        _frame = idleFrame;
        Place();
    }

    void Place()
    {
        face.enabled = _frame >= 0 && Current;   // 기본 얼굴(빈 칸)은 판을 숨겨 대기 그림 얼굴 그대로
        if (!face.enabled) return;
        var c = centers[Mathf.Min(_frame, centers.Length - 1)] + (_override ? _overrideShift : Vector2.zero);
        var s = _override ? _overrideSize : size;
        face.transform.localPosition = new Vector3(c.x, c.y, face.transform.localPosition.z);
        face.transform.localScale = new Vector3(s.x, s.y, 1f);
    }

    void SetTexture(Texture2D tex)
    {
        if (tex == _shown || !tex) return;
        _shown = tex;
        _block.SetTexture(BaseMap, tex);
        face.SetPropertyBlock(_block);
    }

    void Next()
    {
        _left = Mathf.Lerp(holdSeconds.x, holdSeconds.y, (float)_rng.NextDouble());
        int pick = expressions.Length > 1 ? (_current + 1 + _rng.Next(expressions.Length - 1)) % expressions.Length : 0;   // 같은 표정이 연달아 나오지 않게
        if (pick == _current) return;
        _current = pick;
        SetTexture(expressions[pick]);
        if (!_override) Place();
    }
}
