using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class PortTown : ModSystem
{
    private const string Key = "PortDoorPairsV1";
    internal static readonly List<Point> Pairs = new();
    internal static int Missing { get; private set; }
    internal static bool BrokenPortal { get; private set; }
    internal static bool Upset => Missing >= 10 || BrokenPortal;
    private static PortBlueprint plan;
    private int timer;
    private bool settled;

    public override void ClearWorld()
    {
        Pairs.Clear();
        Missing = timer = 0;
        settled = BrokenPortal = false;
        plan = null;
    }

    internal static void ResetForRebuild()
    {
        Pairs.Clear();
        Missing = 0;
        BrokenPortal = false;
        plan = null;
        PortTown instance = ModContent.GetInstance<PortTown>();
        instance.timer = 0;
        instance.settled = false;
    }

    public override void OnWorldUnload() => ClearWorld();

    public override void PostUpdatePlayers()
    {
        // Also runs on the first tick after a subworld load, without relying on
        // vanilla time progression or the town spawn lottery.
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || timer-- > 0)
            return;
        timer = 299;
        Inspect();
        if (!settled || Main.dayTime)
        {
            PortResidentRegistry.Settle();
            settled = true;
        }
    }

    internal static void Inspect()
    {
        var previous = (Missing, BrokenPortal);
        plan ??= new PortBlueprint();
        (Missing, BrokenPortal) = plan.Inspect();
        if (previous != (Missing, BrokenPortal))
            Broadcast();
    }

    internal static void Repair()
    {
        plan.Restore();
        Inspect();
    }

    internal static void Broadcast()
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (Pairs.Count > 0)
            tag[Key] = Pairs;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Pairs.Clear();
        var points = tag.GetList<Point>(Key);
        for (int i = 0; i + 1 < points.Count; i += 2)
        {
            Point a = points[i], b = points[i + 1];
            if (a == b || !PortServices.InBounds(a) || !PortServices.InBounds(b) || Pairs.Contains(a) || Pairs.Contains(b))
                continue;
            Pairs.Add(a);
            Pairs.Add(b);
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Missing);
        writer.Write(BrokenPortal);
        writer.Write(Pairs.Count);
        foreach (Point p in Pairs)
        {
            writer.Write((short)p.X);
            writer.Write((short)p.Y);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        Missing = reader.ReadInt32();
        BrokenPortal = reader.ReadBoolean();
        int count = reader.ReadInt32();
        Pairs.Clear();
        for (int i = 0; i < count; i++)
            Pairs.Add(new Point(reader.ReadInt16(), reader.ReadInt16()));
    }
}
