using System.Collections.Generic;
using UnityEngine;

/// <summary>배치 모드로 옮길 수 있는 설비 하나(이 오브젝트 = 모델 루트, 수평 회전만). 저장에 쓰는 ID, 함께 움직일 것(작업 자리·받침·슬롯·불 등), 걸어서 닿아야 할 자리를 묶는다.
/// 위에 놓인 광석·도구처럼 놓였을 때만 딸려 가는 것은 PropCargo가 맡는다.</summary>
public class PlaceableProp : MonoBehaviour
{
    [Tooltip("저장 ID. 한 번 정하면 바꾸지 말 것(바꾸면 저장한 배치를 잃음)")]
    [SerializeField] string id;
    [Tooltip("조준 판정 콜라이더")]
    [SerializeField] Collider touch;
    [Tooltip("본체 모양 콜라이더(레이어 무관). 조준 판정이 본체를 다 덮지 않는 설비만 넣음. 비우면 조준 판정만 봄")]
    [SerializeField] Collider body;
    [Tooltip("이 설비의 작업 지점(놓인 물건 확인용). 없으면 비움")]
    [SerializeField] WorkStation station;
    [Tooltip("모델 자식이 아니지만 함께 이동·회전할 것(작업 자리, 칼날 자리, 불꽃·불빛 등)")]
    [SerializeField] Transform[] members;
    [Tooltip("플레이어가 걸어가 설 수 있어야 하는 자리")]
    [SerializeField] Transform[] access;
    [Tooltip("켜면 access 중 하나만 닿아도 됨(모루: 어느 쪽 면에서든 씀)")]
    [SerializeField] bool anyAccess;

    readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();
    Rect _local;   // 바닥에서 차지하는 영역(이 오브젝트 방향 기준, 스케일 반영, m)

    /// <summary>조수가 쓰는 중이라 옮길 수 없음.</summary>
    public bool InUse { get; set; }
    public string Id => id;
    public Collider Touch => touch;
    public WorkStation Station => station;
    public Transform[] Access => access;   // 배열 그대로(배치 중 매 프레임 돌아도 열거자를 만들지 않게)
    public bool AnyAccess => anyAccess;
    public Pose Pose => new Pose(transform.position, transform.rotation);
    /// <summary>모델과 함께 움직이는 것의 보이는 메시(미리보기용).</summary>
    public IReadOnlyList<MeshRenderer> Renderers => _renderers;

    void Awake()
    {
        GetComponentsInChildren(false, _renderers);
        foreach (var m in members) _renderers.AddRange(m.GetComponentsInChildren<MeshRenderer>(false));
        _local = Measure();
    }

    /// <summary>조준 광선이 이 설비를 가리킴. nearest = 광선에 가장 먼저 닿은 콜라이더(없으면 null), distance = 거기까지의 거리.</summary>
    public bool Aimed(Collider nearest, Ray ray, float distance)
    {
        if (nearest && nearest == touch) return true;
        return body && ((nearest && nearest.transform.IsChildOf(transform)) || body.Raycast(ray, out _, distance));
    }

    public Footprint FootprintAt(Pose pose) => Footprint.At(_local, pose);

    /// <summary>모델과 딸린 것을 pose로 옮기고, 그 이동을 돌려준다.</summary>
    public RigidMove MoveTo(Pose pose)
    {
        var move = new RigidMove(Pose, pose);
        move.Apply(transform);
        foreach (var m in members) move.Apply(m);
        return move;
    }

    Rect Measure()
    {
        var toLocal = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one).inverse;
        Vector2 min = Vector2.one * float.MaxValue, max = -min;
        foreach (var r in _renderers)
        {
            var b = r.localBounds;
            var m = toLocal * r.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                min = Vector2.Min(min, new Vector2(p.x, p.z));
                max = Vector2.Max(max, new Vector2(p.x, p.z));
            }
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
