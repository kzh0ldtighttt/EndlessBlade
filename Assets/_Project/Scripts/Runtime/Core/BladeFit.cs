using System;
using UnityEngine;

/// <summary>
/// 칼날 하나에 맞춘 부착 위치. 같은 가드라도 칼날마다 위치가 달라야 해서 공용 PartDefinition 소켓 대신 이 값을 쓴다.
/// 블레이드 에디터 툴바의 저장 버튼이 갱신한다(Data/Parts/BladeFits).
/// </summary>
[CreateAssetMenu(menuName = "EndlessBlade/Blade Fit")]
public class BladeFit : ScriptableObject
{
    [Serializable]
    public class HostSockets
    {
        public PartDefinition host;     // 소켓을 가진 파츠(칼날, 가드…)
        public AttachPoint[] sockets;   // 이 칼날에서 쓸 그 파츠의 소켓
    }

    public HostSockets[] hosts = Array.Empty<HostSockets>();

    /// <summary>이 칼날에서 host 파츠가 쓸 소켓. 저장된 값이 없으면 공용 값.</summary>
    public AttachPoint[] SocketsOf(PartDefinition host)
    {
        foreach (var h in hosts)
            if (h.host == host && h.sockets != null && h.sockets.Length > 0) return h.sockets;
        return host.sockets;
    }
}
