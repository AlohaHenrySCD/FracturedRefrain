using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class TrailRoutes : ModSystem
{
    internal const string Prefix = "Mods.FracturedRefrain.Trails.";
    private static readonly TrailRun[] runs = { new(0), new(1), new(2) };

    public override void ClearWorld()
    {
        for (byte i = 0; i < runs.Length; i++) runs[i] = new TrailRun(i);
    }

    // Ride normal join/world updates. Route actions themselves send only one short snapshot.
    public override void NetSend(BinaryWriter writer)
    {
        byte mask = 0;
        foreach (TrailRun run in runs)
            if (run.Active) mask |= (byte)(1 << run.Route);
        writer.Write(mask);
        foreach (TrailRun run in runs)
            if (run.Active) run.Write(writer);
    }

    public override void NetReceive(BinaryReader reader)
    {
        byte mask = reader.ReadByte();
        for (byte i = 0; i < runs.Length; i++)
        {
            TrailRun next = (mask & (1 << i)) != 0 ? TrailRun.Read(reader) : null;
            runs[i] = next != null && next.Route == i && next.Active && next.Valid() ? next : new TrailRun(i);
        }
    }

    internal static void Receive(BinaryReader reader)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        TrailRun next = TrailRun.Read(reader);
        if (next.Valid()) runs[next.Route] = next;
    }

    private static void Publish(TrailRun next)
    {
        next.Revision = (short)(runs[next.Route].Revision % short.MaxValue + 1);
        runs[next.Route] = next;
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)PacketType.TrailState);
        next.Write(packet);
        packet.Send();
    }

    private static void Tell(Player p, string key)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Prefix + key), Color.Wheat, p.whoAmI);
        else
            Main.NewText(Language.GetTextValue(Prefix + key), Color.Wheat);
    }

    private static bool Nearby(Player p, TrailRun run) => p.active && !p.dead && !p.ghost &&
        p.WithinRange(run.Position(0), 52 * 16);

    internal static TrailRun LocalRun(Player p)
    {
        TrailRun nearest = null;
        float best = float.MaxValue;
        foreach (TrailRun run in runs)
        {
            if (!run.Active || !Nearby(p, run)) continue;
            for (int i = 0; i < run.Count; i++)
            {
                float distance = Vector2.DistanceSquared(p.Center, run.Position(i));
                if (distance >= best) continue;
                nearest = run;
                best = distance;
            }
        }
        return nearest;
    }

    private static void Start(Player p, TrailRun replace)
    {
        Point origin = p.Center.ToTileCoordinates();
        int route = TrailSite.Region(origin);
        if (route < 0 || replace != null && route != replace.Route)
        {
            Tell(p, "Where");
            return;
        }
        if (replace == null && runs[route].Active)
        {
            Tell(p, "Occupied");
            return;
        }

        var next = new TrailRun((byte)route) { Progress = 1, Origin = origin };
        if (!TrailSite.Layout(origin, next) || route == 0 && !next.UniqueReadings())
        {
            Tell(p, "Cramped");
            return;
        }
        if (route == 0) next.Sign = Main.rand.Next(3, 6);
        Publish(next);
        Tell(p, "Hint" + route);
    }

    internal static void Handle(Player p, byte data, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !Main.hardMode || !p.active || p.dead || p.ghost || p.CCed || p.noItems ||
            p.HeldItem.ModItem is not RouteCard || data > 8) return;

        TrailRun run = LocalRun(p);
        if (data <= 1)
        {
            if (x != 0 || y != 0) return;
            if (run != null) Tell(p, "Hint" + run.Route);
            else if (data == 1) Tell(p, "Where");
            else Start(p, null);
            return;
        }
        if (run == null || y != run.Route || x != run.Revision) return;
        if (data == 2)
        {
            Start(p, run);
            return;
        }
        int i = data - 3;
        if (i >= run.Count) return;
        Point anchor = run.Points[i];
        if (TrailSite.Region(run.Origin) != run.Route || !TrailSite.Open(anchor) ||
            !TrailSite.Ledge(anchor, run.Route) || (run.Route == 2 && i == 2 && !TrailSite.BasketClear(anchor)))
        {
            Tell(p, "Moved");
            return;
        }
        Vector2 from = p.Center;
        Vector2 target = run.Position(i);
        if (!p.WithinRange(target, 96) || !Collision.CanHitLine(from, 1, 1, target, 1, 1))
        {
            Tell(p, "Closer");
            return;
        }

        string result = run.Act(i, Vector2.Distance(from, target));
        if (result == "Done")
        {
            Publish(new TrailRun(run.Route));
            OutingLog.Unlock(run.Route + 3);
            foreach (Player other in Main.ActivePlayers)
                if (Nearby(other, run)) Tell(other, "Story" + run.Route);
        }
        else if (result != null) Tell(p, result);
        else Publish(run);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.GameUpdateCount % 30 != 0) return;
        foreach (TrailRun run in runs)
        {
            if (!run.Active) continue;
            run.Away += 30;
            foreach (Player p in Main.ActivePlayers)
                if (Nearby(p, run))
                {
                    run.Away = 0;
                    break;
                }
            if (run.Away >= 1200 || !Main.hardMode || !ShatteredFirmamentSystem.InMainWorld)
                Publish(new TrailRun(run.Route));
        }
    }
}
