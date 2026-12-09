using UnityEngine;

/// <summary>플러그를 소켓에 맞췄을 때 파츠가 놓일 월드 위치/회전 (런타임과 에디터 툴이 같이 쓴다).</summary>
public static class AttachMath
{
    public static Pose Place(Pose socket, AttachPoint plug, Vector3 scale)
    {
        var rot = socket.rotation * Quaternion.Inverse(Quaternion.Euler(plug.euler));
        var pos = socket.position - rot * Vector3.Scale(plug.position, scale);
        return new Pose(pos, rot);
    }
}
