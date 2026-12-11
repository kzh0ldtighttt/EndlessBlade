using System.Collections.Generic;

/// <summary>커스터마이즈에서 완성한 검을 다음 씬으로 넘기는 조립 정보(실행 중에만 유지, 저장 안 됨).</summary>
public class SwordLoadout
{
    public struct Part { public PartDefinition def; public PartSlot host; public int socket; }

    public static SwordLoadout Current;
    public PartDefinition blade;
    public readonly List<Part> parts = new List<Part>();

    public static SwordLoadout From(SwordAssembly assembly, PartDefinition blade)
    {
        var loadout = new SwordLoadout { blade = blade };
        var list = new List<SwordAssembly.Attachment>();
        assembly.CollectAttachments(list);
        foreach (var a in list) loadout.parts.Add(new Part { def = a.def, host = a.hostDef.slot, socket = a.socket });
        return loadout;
    }

    /// <summary>같은 소켓에 다시 조립한다: 칼날에 붙는 가드·손잡이 먼저, 그 위에 붙는 보석 나중.</summary>
    public void BuildInto(SwordAssembly assembly)
    {
        assembly.AttachRoot(blade);
        for (int pass = 0; pass < 2; pass++)
            foreach (var p in parts)
                if ((p.host == PartSlot.Blade) == (pass == 0) && assembly.TryGetSocketPose(p.host, p.socket, out var pose))
                    assembly.Attach(p.def, new SocketHit { host = p.host, index = p.socket, pose = pose });
    }
}
