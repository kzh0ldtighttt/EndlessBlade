using UnityEngine;

/// <summary>손이 쥐는 손잡이 모양(장갑 루트 로컬): 막대 하나, 또는 나란한 막대 둘(집게). 둘째 막대는 첫째에서 Side 방향으로 Gap만큼 떨어져 있다.</summary>
public struct HandleRods
{
    public Vector3 Point, Axis, Side;
    public float Radius, Gap;

    /// <summary>점이 어느 막대 표면에서든 reach(m) 안에 있는지.</summary>
    public bool Touches(Vector3 point, float reach)
    {
        float limit = (Radius + reach) * (Radius + reach);
        return Distance(point - Point) < limit || Gap > 0f && Distance(point - Point - Side * Gap) < limit;
    }

    float Distance(Vector3 d) => (d - Axis * Vector3.Dot(d, Axis)).sqrMagnitude;
}
