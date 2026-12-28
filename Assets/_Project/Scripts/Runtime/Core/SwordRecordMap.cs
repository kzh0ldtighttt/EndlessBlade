using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>완성 검의 조립 정보(SwordLoadout: 파츠·소켓·염색한 색)와 저장 형식(SwordRecord) 사이 변환. 파일로 쓰고 읽는 것은 하지 않는다.</summary>
public static class SwordRecordMap
{
    public static SwordRecord ToRecord(SwordLoadout sword)
    {
        var record = new SwordRecord { bladePartId = sword.blade.partId };
        foreach (var p in sword.parts)
            switch (p.def.slot)
            {
                case PartSlot.Guard: record.guardPartId = p.def.partId; record.guardDye = Hex(p.dye); break;
                case PartSlot.Handle: record.handlePartId = p.def.partId; record.handleDye = Hex(p.dye); break;
                case PartSlot.Ornament:
                    record.ornaments.Add(new OrnamentRecord { partId = p.def.partId, hostSlot = p.host, socketId = Sockets(HostOf(sword, p.host))[p.socket].id });
                    break;
            }
        return record;
    }

    /// <summary>카탈로그에 없거나 호환되지 않는 파츠·소켓은 빼고 되살린다. 칼날이 없으면 null.</summary>
    public static SwordLoadout ToLoadout(SwordRecord record, IReadOnlyList<PartDefinition> catalog)
    {
        var sword = new SwordLoadout { blade = Find(catalog, record.bladePartId) };
        if (!sword.blade) return null;
        AddToBlade(sword, Find(catalog, record.guardPartId), record.guardDye);
        AddToBlade(sword, Find(catalog, record.handlePartId), record.handleDye);
        foreach (var o in record.ornaments)
        {
            var def = Find(catalog, o.partId);
            var host = HostOf(sword, o.hostSlot);
            int socket = host ? Array.FindIndex(Sockets(host), s => s.id == o.socketId) : -1;
            if (def && socket >= 0) sword.parts.Add(new SwordLoadout.Part { def = def, host = o.hostSlot, socket = socket });
        }
        return sword;
    }

    static void AddToBlade(SwordLoadout sword, PartDefinition def, string dye)
    {
        if (!def || !sword.blade.Takes(def)) return;
        int socket = Array.FindIndex(Sockets(sword.blade), s => s.accepts == def.slot);
        if (socket >= 0) sword.parts.Add(new SwordLoadout.Part { def = def, host = PartSlot.Blade, socket = socket, dye = Color(dye) });
    }

    static PartDefinition HostOf(SwordLoadout sword, PartSlot slot) => slot == PartSlot.Blade ? sword.blade : sword.parts.Find(p => p.def.slot == slot).def;
    static AttachPoint[] Sockets(PartDefinition host) => host.fit ? host.fit.SocketsOf(host) : host.sockets;

    static PartDefinition Find(IReadOnlyList<PartDefinition> catalog, string id)
    {
        foreach (var d in catalog) if (d && d.partId == id) return d;
        return null;
    }

    static string Hex(Color? dye) => dye.HasValue ? ColorUtility.ToHtmlStringRGB(dye.Value) : "";
    static Color? Color(string hex) => !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : (Color?)null;
}
