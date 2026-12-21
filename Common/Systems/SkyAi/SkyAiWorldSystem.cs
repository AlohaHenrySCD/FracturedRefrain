using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Common.Systems.SkyAi;

public sealed class SkyAiWorldSystem : ModSystem
{
    private static readonly Point[] Centers = new Point[4];
    private static readonly int[] BossTypes = new int[4];
    private static byte built, usable, downed;
    private static bool ownsData, reported;
    public static bool SkyAiGoodWorld { get; internal set; }
    internal static bool InSky => ShatteredFirmamentSystem.InFirmament && Main.maxTilesX == 3200 && Main.maxTilesY == 1400;
    internal static byte Bit(SkyAiKind kind) => (byte)(1 << (int)kind);
    internal static void Register(SkyAiKind kind, int type) => BossTypes[(int)kind] = type;
    internal static int BossType(SkyAiKind kind) => BossTypes[(int)kind];
    public override void Unload() => Array.Clear(BossTypes);

    public override void ClearWorld()
    {
        built = usable = downed = 0;
        ownsData = reported = SkyAiGoodWorld = false;
        Array.Clear(Centers);
    }

    public static bool TryGetCenter(SkyAiKind kind, out Point center)
    {
        center = default;
        if (!InSky || (byte)kind >= 4 || (usable & Bit(kind)) == 0)
            return false;
        center = Centers[(int)kind];
        return true;
    }

    public static bool IsDowned(SkyAiKind kind) => (byte)kind < 4 && (downed & Bit(kind)) != 0;
    internal static void Defeat(SkyAiKind kind)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !TryGetCenter(kind, out _) || IsDowned(kind))
            return;
        downed |= Bit(kind);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (!ShatteredFirmamentSystem.InFirmament)
            return;
        ownsData = true;
        built = tag.GetByte("SkyAiBuiltMask");
        foreach (SkyAiKind k in Kinds)
        {
            Centers[(int)k] = new(tag.GetInt($"SkyAi{k}X"), tag.GetInt($"SkyAi{k}Y"));
            if (tag.GetBool($"DownedSkyAi{k}"))
                downed |= Bit(k);
        }
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // SubworldLibrary may already have switched Current to the destination.
        if (!ownsData)
            return;
        tag["SkyAiBuiltMask"] = built;
        foreach (SkyAiKind k in Kinds)
        {
            tag[$"SkyAi{k}X"] = Centers[(int)k].X;
            tag[$"SkyAi{k}Y"] = Centers[(int)k].Y;
            tag[$"DownedSkyAi{k}"] = IsDowned(k);
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        byte mask = InSky ? usable : (byte)0;
        writer.Write(mask);
        writer.Write(InSky ? downed : (byte)0);
        foreach (SkyAiKind k in Kinds)
        {
            Point c = (mask & Bit(k)) != 0 ? Centers[(int)k] : default;
            writer.Write((short)c.X);
            writer.Write((short)c.Y);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        built = (byte)(reader.ReadByte() & 15);
        downed = (byte)(reader.ReadByte() & 15);
        usable = 0;
        foreach (SkyAiKind k in Kinds)
        {
            Point c = new(reader.ReadInt16(), reader.ReadInt16());
            Centers[(int)k] = c;
            if ((built & Bit(k)) != 0 && Legal(c) && Separated(c))
                usable |= Bit(k);
        }
    }

    private static bool Separated(Point c)
    {
        foreach (SkyAiKind k in Kinds)
            if ((usable & Bit(k)) != 0 && Protection(Centers[(int)k]).Intersects(Protection(c)))
                return false;
        return true;
    }

    public static void EnsureSites()
    {
        if (!InSky || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        ownsData = true;
        usable = 0;
        foreach (SkyAiKind k in Kinds)
        {
            if ((built & Bit(k)) == 0)
                continue;
            Point c = Centers[(int)k];
            if (Legal(c) && Separated(c))
                usable |= Bit(k);
            else
                ModContent.GetInstance<SkyAiWorldSystem>().Mod.Logger.Warn($"Invalid saved {k} site {c}. Preserving record.");
        }
        if ((built & 15) == 15)
            return;

        // Claim existing structures before reserving any new space. Partial traces block rebuilding.
        int[] traces = new int[4], cores = new int[4];
        Point[] found = new Point[4];
        for (int x = 0; x < Main.maxTilesX; x++)
        for (int y = 0; y < Main.maxTilesY; y++)
        {
            Tile t = Main.tile[x, y];
            if (!t.HasTile || TileLoader.GetTile(t.TileType) is not SkyAiTile part || (built & Bit(part.Kind)) != 0)
                continue;
            int index = (int)part.Kind;
            traces[index]++;
            if (part.Piece == Part.Core && t.TileFrameX == 18 && t.TileFrameY == 18)
            {
                cores[index]++;
                found[index] = new(x, y - 38);
            }
        }
        foreach (SkyAiKind k in Kinds)
        {
            int i = (int)k;
            if (traces[i] == 0)
                continue;
            Point c = found[i];
            if (cores[i] == 1 && Legal(c) && Separated(c) && IntactCore(k, c) &&
                Plan(k).Where(pair => pair.Value.Part == Part.Brick).All(pair => Matches(k, c + pair.Key, pair.Value)))
                Commit(k, c);
            else
                ModContent.GetInstance<SkyAiWorldSystem>().Mod.Logger.Warn($"Ambiguous or incomplete {k} site near {c}. Skipped.");
        }
        foreach (SkyAiKind k in Kinds)
        {
            if ((built & Bit(k)) != 0 || traces[(int)k] > 0)
                continue;
            foreach (Point c in Candidates(k))
            {
                if (!Legal(c) || !Separated(c) || !Vacant(Protection(c)) || !BuildSite(k, c))
                    continue;
                Commit(k, c);
                break;
            }
        }
    }

    private static void Commit(SkyAiKind k, Point c)
    {
        Centers[(int)k] = c;
        usable |= Bit(k);
        built |= Bit(k);
        if (Main.netMode != NetmodeID.Server || !Main.player.Take(Main.maxPlayers).Any(p => p != null && SkyAiEncounterSystem.Online(p)))
            return;
        Rectangle r = Building(c);
        for (int x = r.Left; x < r.Right; x += 48)
        for (int y = r.Top; y < r.Bottom; y += 48)
            NetMessage.SendTileSquare(-1, x, y, Math.Min(48, r.Right - x), Math.Min(48, r.Bottom - y));
        NetMessage.SendData(MessageID.WorldData);
    }

    private static bool Vacant(Rectangle r)
    {
        Rectangle pixels = new(r.X * 16, r.Y * 16, r.Width * 16, r.Height * 16);
        foreach (Player player in Main.ActivePlayers)
            if (pixels.Intersects(player.Hitbox))
                return false;
        foreach (Chest chest in Main.chest)
            if (chest != null && r.Intersects(new Rectangle(chest.x, chest.y, 2, 2)))
                return false;
        foreach (Sign sign in Main.sign)
            if (sign != null && r.Intersects(new Rectangle(sign.x, sign.y, 2, 2)))
                return false;
        foreach (Point16 p in TileEntity.ByPosition.Keys)
        {
            if (r.Contains(p.X, p.Y))
                return false;
            if (!WorldGen.InWorld(p.X, p.Y))
                continue;
            TileObjectData data = TileObjectData.GetTileData(Main.tile[p.X, p.Y]);
            if (r.Intersects(new Rectangle(p.X, p.Y, data?.Width ?? 3, data?.Height ?? 3)))
                return false;
        }
        for (int x = r.Left; x < r.Right; x++)
        for (int y = r.Top; y < r.Bottom; y++)
        {
            Tile t = Main.tile[x, y];
            if (t.HasTile || t.WallType != WallID.None || t.LiquidAmount != 0 || t.HasActuator || t.IsActuated ||
                t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.TileColor != PaintID.None || t.WallColor != PaintID.None ||
                t.IsTileInvisible || t.IsWallInvisible || t.IsTileFullbright || t.IsWallFullbright || t.IsHalfBlock || t.Slope != 0)
                return false;
        }
        return true;
    }

    // A Tile is just a handle into the world. Keep every backing value, including unused frame bits.
    private readonly record struct Snapshot(TileTypeData Type, WallTypeData Wall, TileWallWireStateData State,
        LiquidData Liquid, TileWallBrightnessInvisibilityData Coatings)
    {
        public Snapshot(Tile t) : this(t.Get<TileTypeData>(), t.Get<WallTypeData>(), t.Get<TileWallWireStateData>(),
            t.Get<LiquidData>(), t.Get<TileWallBrightnessInvisibilityData>()) { }

        public void Restore(Tile t)
        {
            t.Get<TileTypeData>() = Type;
            t.Get<WallTypeData>() = Wall;
            t.Get<TileWallWireStateData>() = State;
            t.Get<LiquidData>() = Liquid;
            t.Get<TileWallBrightnessInvisibilityData>() = Coatings;
        }
    }

    internal static bool IntactCore(SkyAiKind k, Point c)
    {
        for (int x = 0; x < 3; x++)
        for (int y = 0; y < 3; y++)
            if (!Matches(k, c + new Point(x - 1, y + 37), new(Part.Core, (short)(18 * x), (short)(18 * y))))
                return false;
        return true;
    }

    private static bool Matches(SkyAiKind k, Point p, Cell cell)
    {
        Tile t = Main.tile[p.X, p.Y];
        return t.HasTile && t.TileType == SkyAiTile.TypeFor(k, cell.Part) &&
            (cell.Part == Part.Platform ? t.TileFrameY == 18 * 22 : t.TileFrameX == cell.X && t.TileFrameY == cell.Y);
    }

    private static bool BuildSite(SkyAiKind k, Point c)
    {
        var plan = Plan(k);
        Rectangle band = Building(c);
        band.Inflate(2, 2);
        Snapshot[,] old = new Snapshot[band.Width, band.Height];
        for (int x = 0; x < band.Width; x++)
        for (int y = 0; y < band.Height; y++)
            old[x, y] = new(Main.tile[band.X + x, band.Y + y]);
        if (!Vacant(Protection(c)))
            return false;

        bool success = false;
        try
        {
            foreach ((Point offset, Cell cell) in plan)
            {
                Point p = c + offset;
                Tile t = Main.tile[p.X, p.Y];
                if (t.HasTile)
                    return false;
                if (cell.Part == Part.Platform)
                {
                    if (!WorldGen.PlaceTile(p.X, p.Y, TileID.Platforms, mute: true, forced: false, style: 22))
                        return false;
                    continue;
                }
                t.ResetToType(SkyAiTile.TypeFor(k, cell.Part));
                t.TileFrameX = cell.X;
                t.TileFrameY = cell.Y;
            }
            foreach ((Point offset, Cell cell) in plan)
                if (cell.Part == Part.Platform)
                    WorldGen.TileFrame(c.X + offset.X, c.Y + offset.Y, true);

            for (int x = 0; x < band.Width; x++)
            for (int y = 0; y < band.Height; y++)
            {
                Point p = new(band.X + x, band.Y + y);
                if (plan.TryGetValue(p - c, out Cell cell) ? !Matches(k, p, cell) : old[x, y] != new Snapshot(Main.tile[p.X, p.Y]))
                    return false;
            }
            success = true;
            return true;
        }
        catch (Exception ex)
        {
            ModContent.GetInstance<SkyAiWorldSystem>().Mod.Logger.Warn($"Failed {k} site at {c}", ex);
            return false;
        }
        finally
        {
            if (!success)
                for (int x = 0; x < band.Width; x++)
                for (int y = 0; y < band.Height; y++)
                    old[x, y].Restore(Main.tile[band.X + x, band.Y + y]);
        }
    }

    public override void PostUpdateEverything()
    {
        if (!InSky || Main.netMode == NetmodeID.MultiplayerClient || Main.gameMenu && Main.netMode != NetmodeID.Server)
            return;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!SkyAiEncounterSystem.Online(p))
                continue;
            if (!reported && usable != 15)
            {
                const string key = "Mods.FracturedRefrain.Common.SkyAi.SiteUnavailable";
                if (Main.netMode == NetmodeID.Server)
                    ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key), Color.Gold);
                else
                    Main.NewText(Language.GetTextValue(key), Color.Gold);
            }
            reported = true;
            foreach (SkyAiKind k in Kinds)
                if (BossType(k) > 0 && TryGetCenter(k, out Point c))
                    EnsureGuard(k, c);
            break;
        }
    }

    private static void EnsureGuard(SkyAiKind k, Point c)
    {
        SkyAiSession session = SkyAiEncounterSystem.Get(k);
        bool found = false;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.type != BossType(k))
                continue;
            if (session != null && session.BossSlot == npc.whoAmI)
                continue;
            if (session == null && !found && npc.ai[0] == 0)
                found = true;
            else
                Remove(npc);
        }
        if (!found && session == null)
            Spawn(k, c, false);
    }

    internal static SkyAiBoss Spawn(SkyAiKind k, Point c, bool challenge)
    {
        int type = BossType(k);
        if (type <= 0 || Main.netMode == NetmodeID.MultiplayerClient)
            return null;
        Vector2 pos = World(c, -5, 37);
        int slot = NPC.NewNPC(new EntitySource_Misc("SkyAiSanctum"), (int)pos.X,
            (int)pos.Y + ContentSamples.NpcsByNetId[type].height / 2, type, ai0: challenge ? 1 : 0);
        if ((uint)slot >= Main.maxNPCs)
            return null;
        NPC npc = Main.npc[slot];
        npc.Center = pos;
        npc.netUpdate = true;
        return npc.ModNPC as SkyAiBoss;
    }

    internal static void Remove(NPC npc)
    {
        npc.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
    }
}
