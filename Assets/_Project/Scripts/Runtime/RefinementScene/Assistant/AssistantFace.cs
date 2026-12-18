using UnityEngine;

/// <summary>조수 정면 대기 그림 위에 표정을 겹친다. 표정은 holdSeconds 사이 무작위 시간마다 무작위로 바뀌고(이동과 따로 돎),
/// 정면 대기 프레임이 보일 때만 그 프레임의 얼굴 자리에 표시한다(자리 = Tools/CharacterFrames/walk_frames.py 출력).</summary>
public class AssistantFace : MonoBehaviour
{
    [Tooltip("표정 판(앞면 그림 Quad의 자식)")]
    [SerializeField] MeshRenderer face;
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

    public Texture2D Current => _current >= 0 ? expressions[_current] : null;

    void Awake()
    {
        _block = new MaterialPropertyBlock();
        face.transform.localScale = new Vector3(size.x, size.y, 1f);
        face.enabled = false;
        Next();
    }

    void Update()
    {
        if ((_left -= Time.deltaTime) <= 0f) Next();
    }

    /// <summary>정면 대기 프레임 번호(0부터), 보이지 않으면 -1.</summary>
    public void Show(int idleFrame)
    {
        if (idleFrame == _frame) return;
        _frame = idleFrame;
        face.enabled = idleFrame >= 0;
        if (idleFrame < 0) return;
        var c = centers[Mathf.Min(idleFrame, centers.Length - 1)];
        face.transform.localPosition = new Vector3(c.x, c.y, face.transform.localPosition.z);
    }

    void Next()
    {
        _left = Mathf.Lerp(holdSeconds.x, holdSeconds.y, (float)_rng.NextDouble());
        int pick = expressions.Length > 1 ? (_current + 1 + _rng.Next(expressions.Length - 1)) % expressions.Length : 0;   // 같은 표정이 연달아 나오지 않게
        if (pick == _current) return;
        _current = pick;
        _block.SetTexture(BaseMap, expressions[pick]);
        face.SetPropertyBlock(_block);
    }
}
