using UnityEngine;

/// <summary>기준 물체가 from에서 to로 옮겨 갈 때, 거기 딸린 점·자세가 함께 이동·회전한 값(크기는 그대로).</summary>
public readonly struct RigidMove
{
    readonly Vector3 _from, _to;
    readonly Quaternion _turn;

    public RigidMove(Pose from, Pose to)
    {
        _from = from.position;
        _to = to.position;
        _turn = to.rotation * Quaternion.Inverse(from.rotation);
    }

    public Vector3 Point(Vector3 p) => _to + _turn * (p - _from);
    public Pose Of(Pose p) => new Pose(Point(p.position), _turn * p.rotation);
    public void Apply(Transform t) => t.SetPositionAndRotation(Point(t.position), _turn * t.rotation);
}
