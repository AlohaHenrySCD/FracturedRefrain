using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Players;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems;

// Unacknowledged successful world edits survive disconnects. Failure or an
// absent debit leaves both the pool and the sealed container unchanged.
public sealed class SilverJugReceipts : ModSystem
{
    private static readonly Dictionary<Guid, bool> committed = new();

    internal static bool TryGet(Guid id, out bool pour) => committed.TryGetValue(id, out pour);
    internal static void Commit(Guid id, bool pour) => committed.Add(id, pour);
    internal static void Acknowledge(Guid id) => committed.Remove(id);

    public override void Load()
    {
        PacketHandler.Register(PacketType.SilverJugTransfer, (reader, sender, size) =>
            SilverJugPlayer.Handle(reader, sender, PacketType.SilverJugTransfer, size));
        PacketHandler.Register(PacketType.SilverJugResult, (reader, sender, size) =>
            SilverJugPlayer.Handle(reader, sender, PacketType.SilverJugResult, size));
    }

    public override void ClearWorld() => committed.Clear();

    public override void SaveWorldData(TagCompound tag)
    {
        if (committed.Count == 0)
            return;
        var entries = new List<string>();
        foreach ((Guid id, bool pour) in committed)
            entries.Add((pour ? "P" : "D") + id.ToString("N"));
        tag["SilverJugClaims"] = entries;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        committed.Clear();
        foreach (string entry in tag.GetList<string>("SilverJugClaims"))
            if (entry.Length == 33 && entry[0] is 'D' or 'P' &&
                Guid.TryParseExact(entry[1..], "N", out Guid id) && id != Guid.Empty)
                committed[id] = entry[0] == 'P';
    }
}
