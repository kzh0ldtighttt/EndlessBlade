using UnityEngine;
using UnityEngine.AI;

/// <summary>대장간 구석의 2D 조수(이 오브젝트 = 이동 구역 가운데, +z = 방 안쪽). 바닥에 선 판(card)이 구역 안에서 네 방향 중 하나로 짧게 걷기를 되풀이한다.
/// 길 전체가 내비메시(바닥) 위인 곳으로만 가고, 판은 수직으로 선 채 보는 쪽을 향한다.</summary>
public class AssistantWalker : MonoBehaviour
{
    [Tooltip("움직이는 판(이 오브젝트 자식, 원점 = 발바닥)")]
    [SerializeField] Transform card;
    [SerializeField] MeshRenderer picture;
    [Tooltip("1인칭 카메라")]
    [SerializeField] Transform viewer;

    [Header("이동")]
    [Tooltip("이동 구역의 절반 크기(m: 좌우, 앞뒤)")]
    [SerializeField] Vector2 halfSize = new Vector2(0.7f, 0.7f);
    [Tooltip("한 번에 걷는 거리(m, 최소·최대)")]
    [SerializeField] Vector2 stepRange = new Vector2(0.4f, 1f);
    [SerializeField, Min(0.05f)] float speed = 0.5f;

    [Header("걷기 프레임")]
    [Tooltip("프레임을 한 바퀴 도는 동안 걷는 거리(m)")]
    [SerializeField, Min(0.1f)] float strideMeters = 0.9f;
    [SerializeField] Texture2D[] front, back, left, right;

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    readonly System.Random _rng = new System.Random();
    MaterialPropertyBlock _block;
    System.Func<Vector2, bool> _clear;
    Vector2 _at, _to;
    Texture2D[] _frames;
    Texture2D _shown;
    float _walked;

    void Awake()
    {
        _block = new MaterialPropertyBlock();
        _clear = to => !NavMesh.Raycast(World(_at), World(to), out _, NavMesh.AllAreas);
        _frames = front;
    }

    void Update()
    {
        if (_at == _to) NextStep();
        var before = _at;
        _at = Vector2.MoveTowards(_at, _to, speed * Time.deltaTime);
        _walked += (_at - before).magnitude;
        var position = World(_at);
        var away = position - viewer.position;
        away.y = 0f;
        card.SetPositionAndRotation(position, away.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(away) : card.rotation);
        Show(_frames[(int)(_walked / strideMeters * _frames.Length) % _frames.Length]);
    }

    void NextStep()
    {
        if (!WalkPlan.TryNext(_at, halfSize, Mathf.Lerp(stepRange.x, stepRange.y, (float)_rng.NextDouble()), _rng, _clear, out _to)) return;
        var move = World(_to) - World(_at);
        var toViewer = viewer.position - World(_at);
        switch (WalkPlan.SideSeen(new Vector2(move.x, move.z), new Vector2(toViewer.x, toViewer.z)))
        {
            case WalkSide.Front: _frames = front; break;
            case WalkSide.Back: _frames = back; break;
            case WalkSide.Left: _frames = left; break;
            default: _frames = right; break;
        }
    }

    void Show(Texture2D frame)
    {
        if (frame == _shown) return;
        _shown = frame;
        _block.SetTexture(BaseMap, frame);
        picture.SetPropertyBlock(_block);
    }

    Vector3 World(Vector2 local) => transform.TransformPoint(new Vector3(local.x, 0f, local.y));

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(halfSize.x * 2f, 0.02f, halfSize.y * 2f));
    }
}
