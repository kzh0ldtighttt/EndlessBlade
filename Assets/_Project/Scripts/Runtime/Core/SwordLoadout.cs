using System.Collections.Generic;
using UnityEngine;

/// <summary>커스터마이즈에서 완성한 검을 다음 씬으로 넘기는 조립 정보(실행 중에만 유지, 저장 안 됨).</summary>
public class SwordLoadout
{
    public struct Part { public PartDefinition def; public PartSlot host; public int socket; public Color? dye; }

    public static SwordLoadout Current;
    public PartDefinition blade;
    public readonly List<Part> parts = new List<Part>();

    public static SwordLoadout From(SwordAssembly assembly, PartDefinition blade)
    {
        var loadout = new SwordLoadout { blade = blade };
        var list = new List<SwordAssembly.Attachment>();
        assembly.CollectAttachments(list);
        foreach (var a in list) loadout.parts.Add(new Part { def = a.def, host = a.hostDef.slot, socket = a.socket, dye = a.dye });
        return loadout;
    }

    /// <summary>host에서 def를 받는 소켓마다 하나씩 더한다(보석은 가드 앞뒤 모두).</summary>
    public void Add(PartDefinition def, PartDefinition host)
    {
        var sockets = host.fit ? host.fit.SocketsOf(host) : host.sockets;
        for (int i = 0; i < sockets.Length; i++)
            if (sockets[i].accepts == def.slot) parts.Add(new Part { def = def, host = host.slot, socket = i });
    }

    /// <summary>칼날까지 새로 만들어 조립한다.</summary>
    public void BuildInto(SwordAssembly assembly)
    {
        assembly.AttachRoot(blade);
        AttachParts(assembly);
    }

    /// <summary>칼날이 이미 있는 assembly의 같은 소켓에 파츠를 붙인다: 칼날에 붙는 가드·손잡이 먼저, 그 위에 붙는 보석 나중.</summary>
    public void AttachParts(SwordAssembly assembly)
    {
        for (int pass = 0; pass < 2; pass++)
            foreach (var p in parts)
                if ((p.host == PartSlot.Blade) == (pass == 0) && assembly.TryGetSocketPose(p.host, p.socket, out var pose))
                {
                    assembly.Attach(p.def, new SocketHit { host = p.host, index = p.socket, pose = pose });
                    if (p.dye.HasValue) assembly.SetDye(p.def.slot, p.dye);
                }
    }
}
