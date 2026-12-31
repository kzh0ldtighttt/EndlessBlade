using UnityEngine;

/// <summary>던진 물건이 얹힐 수 있는 설비 윗면 하나(이 오브젝트 = 윗면 한가운데, 설비 모델의 자식이라 배치를 바꿔도 따라감). 트레이·받침처럼 늘 물건이 있는 곳은 범위에서 뺀다.</summary>
public class RestTop : MonoBehaviour
{
    [Tooltip("물건을 받치는 범위(m: 이 오브젝트의 x, z)")]
    [SerializeField] Vector2 size = Vector2.one;
    [Tooltip("이 윗면을 쓰는 작업 지점(없으면 비움)")]
    [SerializeField] WorkStation station;
    [Tooltip("이 윗면이 속한 모델(위에 놓을 때 이 아래 콜라이더와는 겹쳐도 됨)")]
    [SerializeField] Transform body;
    [Tooltip("던진 물건을 받음(끄면 상점 매대처럼 놓인 물건을 알아보기만 함)")]
    [SerializeField] bool catches = true;

    const float Above = 0.7f, Below = 0.06f;

    public WorkStation Station => station;
    public bool Catches => catches;
    public Vector2 Size => size;
    public float Height => transform.position.y;
    public bool Owns(Collider c) => c.transform.IsChildOf(body);

    /// <summary>p가 윗면 바로 위 공간(수평으로 margin까지 밖 포함).</summary>
    public bool Over(Vector3 p, float margin = 0f)
    {
        var local = Local(p);
        return Mathf.Abs(local.x) <= size.x * 0.5f + margin && Mathf.Abs(local.y) <= size.y * 0.5f + margin;
    }

    /// <summary>가운데가 p인 물건이 이 윗면에 놓여 있음.</summary>
    public bool Holds(Vector3 p) => p.y > Height - Below && p.y < Height + Above && Over(p, 0.05f);

    /// <summary>차지하는 크기 item(물건 로컬 x, z)인 물건이 pose에서 떨어지지 않고 놓임.</summary>
    public bool Stable(Rect item, Pose pose) =>
        RestArea.Stable(size * 0.5f, item, Local(pose.position), Mathf.DeltaAngle(transform.eulerAngles.y, pose.rotation.eulerAngles.y));

    /// <summary>body가 가장 많이 튀어나온 변의 바깥쪽 방향(튀어나온 곳이 없으면 0).</summary>
    public Vector3 Off(in Footprint body)
    {
        var best = Vector3.zero;
        float most = 0f;
        for (int i = 0; i < 4; i++)
        {
            var side = Quaternion.Euler(0f, transform.eulerAngles.y + i * 90f, 0f) * Vector3.forward;
            var axis = new Vector2(side.x, side.z);
            float over = Vector2.Dot(body.Center - new Vector2(transform.position.x, transform.position.z), axis) + body.Extent(axis) - (i % 2 == 0 ? size.y : size.x) * 0.5f;
            if (over <= most) continue;
            most = over;
            best = side;
        }
        return best;
    }

    Vector2 Local(Vector3 p)
    {
        var d = Quaternion.Inverse(transform.rotation) * (p - transform.position);   // 설비 모델의 스케일은 빼고 m로
        return new Vector2(d.x, d.z);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(size.x, 0.005f, size.y));
    }
}
