using UnityEngine;

/// <summary>화로의 불 영역(이 Transform의 단위 정육면체: 위치·회전·크기를 씬에서 맞춘다). 재료의 실제 형상이 닿았는지만 판정한다.</summary>
public class FireZone : MonoBehaviour
{
    const float Near = 2f;   // 이보다 멀면(m) 꼭짓점을 보지 않음

    /// <summary>지금 형태의 꼭짓점이 하나라도 불 안에 있는지(칼끝만 닿아도 참, 집게·손은 보지 않음).</summary>
    public bool Touches(OreView ore)
    {
        if ((ore.transform.position - transform.position).sqrMagnitude > Near * Near) return false;
        var toZone = transform.worldToLocalMatrix * ore.transform.localToWorldMatrix;
        foreach (var point in ore.ShapePoints)
        {
            var p = toZone.MultiplyPoint3x4(point);
            if (Mathf.Abs(p.x) <= 0.5f && Mathf.Abs(p.y) <= 0.5f && Mathf.Abs(p.z) <= 0.5f) return true;
        }
        return false;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0.1f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
    }
}
