using UnityEngine;

/// <summary>몸(수평 방향) 기준 좌우 반전. 왼손·오른손 장갑이 서로 거울상 모델이라 회전도 같은 방식으로 반전하면 맞는 손 자세가 된다(순수 계산).</summary>
public static class HandMirror
{
    /// <param name="origin">몸 가운데(카메라 위치)</param>
    /// <param name="body">몸 방향(수평 회전)</param>
    public static Pose Mirror(Pose pose, Vector3 origin, Quaternion body)
    {
        var inverse = Quaternion.Inverse(body);
        var p = inverse * (pose.position - origin);
        var r = inverse * pose.rotation;
        return new Pose(origin + body * new Vector3(-p.x, p.y, p.z), body * new Quaternion(r.x, -r.y, -r.z, r.w));
    }
}
