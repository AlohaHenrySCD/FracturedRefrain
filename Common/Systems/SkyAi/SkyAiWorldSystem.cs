using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

namespace FracturedRefrain.Common.Systems.SkyAi;

public sealed class SkyAiWorldSystem : ModSystem
{
    private static readonly Point[] Centers = new Point[4];
    private static readonly int[] BossTypes = new int[4];
    private const byte CabinetVersion = 2, IlluminatedVersion = 3;
    private static byte built, usable, downed, layoutVersion;
    private static bool ownsData, starSeaData;
    public static bool SkyAiGoodWorld { get; internal set; }
    internal static bool InSky => ShatteredFirmamentSystem.InFirmament && Main.maxTilesX == 3200 && Main.maxTilesY == 1400;
    internal static bool HiddenArcades => InSky && FirmamentTerrain.HasHiddenInteriors;
    internal static bool IsSkyAiWorld => InSky || Grove.Active;
    // Hook registration runs before a world is loaded. Only Star Sea's Neon has a playable encounter.
    internal static bool ChallengeEnabled(SkyAiKind kind) => kind == SkyAiKind.Neon;
    internal static bool IsSiteOpen(SkyAiKind kind) =>
        ChallengeEnabled(kind) && Grove.Active && TryGetCenter(kind, out _);
    internal static bool Admitted(Player player, SkyAiKind kind) =>
        IsSiteOpen(kind) && player.GetModPlayer<HarborPlayer>().InNeonArcade;
    internal static byte Bit(SkyAiKind kind) => (byte)(1 << (int)kind);
    internal static void Register(SkyAiKind kind, int type) => BossTypes[(int)kind] = type;
    internal static int BossType(SkyAiKind kind) => BossTypes[(int)kind];
    public override void Unload() => Array.Clear(BossTypes);

    public override void ClearWorld()
    {
        built = usable = downed = 0;
        layoutVersion = 1;
        ownsData = starSeaData = SkyAiGoodWorld = false;
        Array.Clear(Centers);
    }

    public static bool TryGetCenter(SkyAiKind kind, out Point center)
    {
        center = default;
        if (!IsSkyAiWorld || (byte)kind >= 4 || (usable & Bit(kind)) == 0)
            return false;
        center = Centers[(int)kind];
        return true;
    }

    // The harbor owns this display cabinet. Only materials and structure protection
    // use its coordinates. It never becomes a registered encounter or a sky save entry.
    internal static bool BuildHarborArcade() =>
        Main.netMode != NetmodeID.MultiplayerClient && HarborMap.Active && BuildSite(SkyAiKind.Claude, HarborArcade.Center);

    internal static bool TryGetSite(int x, int y, out SkyAiKind kind, out Point offset)
    {
        if (HarborSystem.HasArcade && HarborMap.Active && Building(HarborArcade.Center).Contains(x, y))
        {
            kind = SkyAiKind.Claude;
            offset = new Point(x, y) - HarborArcade.Center;
            return true;
        }
        if (usable != 0 && IsSkyAiWorld)
            foreach (SkyAiKind k in Kinds)
            {
                Point c = Centers[(int)k];
                if ((usable & Bit(k)) == 0 || !Building(c).Contains(x, y))
                    continue;
                kind = k;
                offset = new(x - c.X, y - c.Y);
                return true;
            }
        kind = default;
        offset = default;
        return false;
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
        // HarborSystem may not have read its own tag yet. PostReadFile checks the grove.
        starSeaData = HarborMap.Active;
        if (!starSeaData && !ShatteredFirmamentSystem.InFirmament)
            return;
        ownsData = !starSeaData || tag.ContainsKey("SkyAiBuiltMask");
        built = tag.GetByte("SkyAiBuiltMask");
        if (starSeaData)
            built &= Bit(SkyAiKind.Neon);
        layoutVersion = tag.ContainsKey("SkyAiLayoutVersion") ? tag.GetByte("SkyAiLayoutVersion") : (byte)1;
        foreach (SkyAiKind k in Kinds)
        {
            if (starSeaData && k != SkyAiKind.Neon)
                continue;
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
        tag["SkyAiLayoutVersion"] = layoutVersion;
        foreach (SkyAiKind k in Kinds)
        {
            if (starSeaData && k != SkyAiKind.Neon)
                continue;
            tag[$"SkyAi{k}X"] = Centers[(int)k].X;
            tag[$"SkyAi{k}Y"] = Centers[(int)k].Y;
            tag[$"DownedSkyAi{k}"] = IsDowned(k);
        }
    }

    public override void NetSend(BinaryWriter writer)
    {
        byte mask = IsSkyAiWorld ? usable : (byte)0;
        writer.Write(mask);
        writer.Write(IsSkyAiWorld ? downed : (byte)0);
        foreach (SkyAiKind k in Kinds)
        {
            Point c = (mask & Bit(k)) != 0 ? Centers[(int)k] : default;
            writer.Write((short)c.X);
            writer.Write((short)c.Y);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        // WorldData hooks have no guaranteed order relative to HarborSystem.
        bool sea = HarborMap.Active;
        int allowed = sea ? Bit(SkyAiKind.Neon) : InSky ? 15 : 0;
        built = (byte)(reader.ReadByte() & allowed);
        downed = (byte)(reader.ReadByte() & allowed);
        usable = 0;
        foreach (SkyAiKind k in Kinds)
        {
            Point c = new(reader.ReadInt16(), reader.ReadInt16());
            Centers[(int)k] = c;
            if ((built & Bit(k)) != 0 && (sea ? c == Grove.NeonCenter : Legal(c) && Separated(c)))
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

    internal static void EnsureNeon()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Grove.Active)
            return;
        ownsData = starSeaData = true;
        const SkyAiKind kind = SkyAiKind.Neon;
        Point c = Grove.NeonCenter;
        usable = 0;
        if ((built & Bit(kind)) != 0)
        {
            // Never move a recorded cabinet or overwrite a damaged one on load.
            if (Centers[(int)kind] == c && IntactCore(kind, c))
                usable = Bit(kind);
            return;
        }
        // A full blueprint at the reserved site can recover its missing record.
        // A partial footprint fails both the fingerprint and BuildSite's vacancy test.
        if (Plan(kind).All(pair => Matches(kind, c + pair.Key, pair.Value)) || BuildSite(kind, c))
        {
            layoutVersion = IlluminatedVersion;
            Commit(kind, c);
        }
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
        byte existing = usable;
        if ((built & 15) != 15)
            FindMissingSites(ref existing);
        if (HiddenArcades && layoutVersion < IlluminatedVersion)
        {
            bool complete = (built & 15) == usable;
            foreach (SkyAiKind k in Kinds)
            {
                if ((existing & Bit(k)) == 0)
                    continue;
                Point c = Centers[(int)k];
                if (BuildSite(k, c, upgrade: true))
                    SyncSite(c);
                else
                    complete = false;
            }
            // Do not mark failed migrations complete. An interrupted upgrade can revisit already coated cells.
            if (complete)
                layoutVersion = IlluminatedVersion;
        }
        GlitchAltarSystem.EnsureAltarSite();
    }

    private static void FindMissingSites(ref byte existing)
    {
        // Claim existing structures before reserving any new space. Partial traces block rebuilding.
        int[] traces = new int[4], cores = new int[4];
        Point[] found = new Point[4];
        int start = HiddenArcades ? 0 : FirmamentTerrain.SkyTop;
        int end = HiddenArcades ? FirmamentTerrain.SkyTop : Main.maxTilesY;
        for (int x = 0; x < Main.maxTilesX; x++)
        for (int y = start; y < end; y++)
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
            bool Fingerprint(IReadOnlyDictionary<Point, Cell> plan) =>
                plan.Where(pair => pair.Value.Part == Part.Brick).All(pair => Matches(k, c + pair.Key, pair.Value));
            if (cores[i] == 1 && Legal(c) && Separated(c) && IntactCore(k, c) &&
                (Fingerprint(Plan(k)) || layoutVersion < CabinetVersion && Fingerprint(LegacyPlan(k))))
            {
                Commit(k, c);
                existing |= Bit(k);
            }
            else
                ModContent.GetInstance<SkyAiWorldSystem>().Mod.Logger.Warn($"Ambiguous or incomplete {k} site near {c}. Skipped.");
        }
        // Older worlds retain their exposed cabinets. Do not place new ones there.
        if (!HiddenArcades)
            return;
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
        SyncSite(c);
    }

    private static void SyncSite(Point c)
    {
        if (Main.netMode != NetmodeID.Server || !Main.player.Take(Main.maxPlayers).Any(p => p != null && SkyAiEncounterSystem.Online(p)))
            return;
        Rectangle r = Building(c);
        for (int x = r.Left; x < r.Right; x += 48)
        for (int y = r.Top; y < r.Bottom; y += 48)
            NetMessage.SendTileSquare(-1, x, y, Math.Min(48, r.Right - x), Math.Min(48, r.Bottom - y));
        NetMessage.SendData(MessageID.WorldData);
    }

    private static IEnumerable<Rectangle> OccupiedObjects()
    {
        foreach (Chest chest in Main.chest)
            if (chest != null)
                yield return new(chest.x, chest.y, 2, 2);
        foreach (Sign sign in Main.sign)
            if (sign != null)
                yield return new(sign.x, sign.y, 2, 2);
        foreach (Point16 p in TileEntity.ByPosition.Keys)
        {
            if (!WorldGen.InWorld(p.X, p.Y))
                continue;
            TileObjectData data = TileObjectData.GetTileData(Main.tile[p.X, p.Y]);
            yield return new(p.X, p.Y, data?.Width ?? 3, data?.Height ?? 3);
        }
    }

    private static bool HasExtras(Tile t, bool existingCabinet = false) =>
        t.LiquidAmount != 0 || t.HasActuator || t.IsActuated || t.RedWire || t.BlueWire || t.GreenWire ||
        t.YellowWire || t.TileColor != PaintID.None || t.WallColor != PaintID.None || t.IsTileInvisible ||
        t.IsWallInvisible || t.IsHalfBlock || t.Slope != 0 ||
        t.IsTileFullbright && (!existingCabinet || !t.HasTile) || t.IsWallFullbright && !existingCabinet;

    private static bool Vacant(Rectangle r)
    {
        Rectangle pixels = new(r.X * 16, r.Y * 16, r.Width * 16, r.Height * 16);
        foreach (Player player in Main.ActivePlayers)
            if (pixels.Intersects(player.Hitbox))
                return false;
        if (OccupiedObjects().Any(area => area.Intersects(r)))
            return false;
        for (int x = r.Left; x < r.Right; x++)
        for (int y = r.Top; y < r.Bottom; y++)
        {
            Tile t = Main.tile[x, y];
            if (t.HasTile || t.WallType != WallID.None || HasExtras(t))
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
        return t.HasTile && t.TileType == SkyAiStructureTile.TypeFor(k, cell.Part) &&
            (cell.Part == Part.Platform ? t.TileFrameY == 0 && t.TileFrameX is >= 0 and < 486 && t.TileFrameX % 18 == 0
                : t.TileFrameX == cell.X && t.TileFrameY == cell.Y);
    }

    private static bool LegacyTile(SkyAiKind k, Point c, Point p)
    {
        if (!LegacyPlan(k).TryGetValue(p - c, out Cell old))
            return false;
        if (old.Part != Part.Platform)
            return Matches(k, p, old);
        Tile t = Main.tile[p.X, p.Y];
        return t.HasTile && t.TileType == TileID.Platforms && t.TileFrameY == 22 * 18 &&
            t.TileFrameX is >= 0 and < 486 && t.TileFrameX % 18 == 0;
    }

    private static ushort PlannedWall(Point offset, bool place) =>
        Screen(offset) ? ArcadeWall.ScreenType : place ? ArcadeWall.CasingType : (ushort)WallID.None;

    // Protect whole objects and their supports, even if a chest or entity straddles B.
    private static HashSet<Point> Preserve(SkyAiKind k, Point c, Rectangle bounds, bool existingCabinet)
    {
        HashSet<Point> keep = new();
        void Reserve(Rectangle area)
        {
            area = Rectangle.Intersect(bounds, area);
            for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
                keep.Add(new(x, y));
        }
        foreach (Rectangle footprint in OccupiedObjects())
        {
            Rectangle area = footprint;
            area.Inflate(1, 1);
            Reserve(area);
        }
        foreach (Player player in Main.ActivePlayers)
        {
            Rectangle hitbox = player.Hitbox;
            Reserve(new(hitbox.Left / 16, hitbox.Top / 16, (hitbox.Right - 1) / 16 - hitbox.Left / 16 + 1,
                (hitbox.Bottom - 1) / 16 - hitbox.Top / 16 + 1));
        }
        // Furniture just outside the footprint may still rest on a legacy edge block.
        for (int x = bounds.Left - 1; x <= bounds.Right; x++)
        for (int y = bounds.Top - 1; y <= bounds.Bottom; y++)
        {
            Point p = new(x, y);
            Tile t = Main.tile[x, y];
            Point offset = p - c;
            bool planned = Plan(k).TryGetValue(offset, out Cell cell);
            if (bounds.Contains(p))
            {
                // v2 already owns its walls. Only fill vacant lamp slots on the original screen.
                ushort wall = existingCabinet ? PlannedWall(offset, planned) : (ushort)WallID.None;
                if (t.WallType != wall || HasExtras(t, existingCabinet) ||
                    existingCabinet && planned && !t.HasTile && cell.Part != Part.Lamp)
                    keep.Add(p);
            }
            if (!t.HasTile || (existingCabinet ? planned && Matches(k, p, cell) : LegacyTile(k, c, p)))
                continue;
            if (Main.tileFrameImportant[t.TileType])
                Reserve(new(x - 1, y - 1, 3, 3));
            else if (bounds.Contains(p))
                keep.Add(p);
        }

        // Do not leave a partial old lamp or install only part of a new multi-tile.
        void PreserveObjects(IReadOnlyDictionary<Point, Cell> plan)
        {
            foreach ((Point offset, Cell cell) in plan)
            {
                if (cell.Part is not (Part.Lamp or Part.Core or Part.Button) || !keep.Contains(c + offset))
                    continue;
                int size = cell.Part == Part.Core ? 3 : 2;
                Reserve(new(c.X + offset.X - cell.X / 18, c.Y + offset.Y - cell.Y / 18, size, size));
            }
        }
        if (!existingCabinet)
            PreserveObjects(LegacyPlan(k));
        PreserveObjects(Plan(k));
        return keep;
    }

    private static bool BuildSite(SkyAiKind k, Point c, bool upgrade = false)
    {
        if (!upgrade && !Vacant(Protection(c)))
            return false;
        var plan = Plan(k);
        Rectangle bounds = Building(c);
        Snapshot[,] old = new Snapshot[bounds.Width, bounds.Height];
        for (int x = 0; x < bounds.Width; x++)
        for (int y = 0; y < bounds.Height; y++)
            old[x, y] = new(Main.tile[bounds.X + x, bounds.Y + y]);

        bool success = false;
        try
        {
            bool existingCabinet = upgrade && layoutVersion >= CabinetVersion;
            HashSet<Point> keep = upgrade ? Preserve(k, c, bounds, existingCabinet) : new();
            if (upgrade && !existingCabinet)
                foreach ((Point offset, Cell cell) in LegacyPlan(k))
                {
                    Point p = c + offset;
                    if (cell.Part == Part.Core || keep.Contains(p) || !LegacyTile(k, c, p))
                        continue;
                    Main.tile[p.X, p.Y].ClearTile();
                }

            // Direct writes only. Broad framing or placement could break adjacent player furniture.
            for (int x = bounds.Left; x < bounds.Right; x++)
            for (int y = bounds.Top; y < bounds.Bottom; y++)
            {
                Point p = new(x, y);
                Point offset = p - c;
                if (keep.Contains(p))
                    continue;
                Tile t = Main.tile[x, y];
                bool place = plan.TryGetValue(offset, out Cell cell);
                ushort wall = PlannedWall(offset, place);
                if (wall == WallID.None)
                    continue;
                if (t.WallType != (existingCabinet ? wall : WallID.None) ||
                    t.HasTile && !(place && (existingCabinet || cell.Part == Part.Core) && Matches(k, p, cell)))
                    throw new InvalidOperationException($"Occupied cabinet cell {p}");
                if (place && !t.HasTile)
                {
                    t.ResetToType(SkyAiStructureTile.TypeFor(k, cell.Part));
                    t.TileFrameX = cell.X;
                    t.TileFrameY = cell.Y;
                }
                if (place)
                    t.IsTileFullbright = true;
                t.WallType = wall;
                t.IsWallFullbright = true;
            }

            foreach ((Point offset, Cell cell) in plan)
            {
                Point p = c + offset;
                if (existingCabinet || cell.Part != Part.Platform || keep.Contains(p))
                    continue;
                // Straight segments use atlas frames 0 (middle), 1/2 (ends), 5 (isolated).
                bool Connected(int x) => !keep.Contains(new(x, p.Y)) &&
                    plan.TryGetValue(new(x - c.X, offset.Y), out Cell neighbor) && neighbor.Part == Part.Platform;
                Tile platform = Main.tile[p.X, p.Y];
                platform.TileFrameX = (short)(18 * ((Connected(p.X - 1), Connected(p.X + 1)) switch
                {
                    (true, true) => 0, (true, false) => 1, (false, true) => 2, _ => 5
                }));
            }

            for (int x = 0; x < bounds.Width; x++)
            for (int y = 0; y < bounds.Height; y++)
            {
                Point p = new(bounds.X + x, bounds.Y + y);
                Point offset = p - c;
                Tile t = Main.tile[p.X, p.Y];
                bool place = plan.TryGetValue(offset, out Cell cell);
                ushort wall = PlannedWall(offset, place);
                bool legacy = upgrade && !existingCabinet && LegacyPlan(k).ContainsKey(offset);
                if (keep.Contains(p) || wall == WallID.None && !legacy)
                {
                    if (old[x, y] != new Snapshot(t))
                        throw new InvalidOperationException($"Unexpected cabinet change at {p}");
                    continue;
                }
                if (t.WallType != wall || t.IsWallFullbright != (wall != WallID.None) ||
                    t.IsTileFullbright != place || (place ? !Matches(k, p, cell) : t.HasTile))
                    throw new InvalidOperationException($"Invalid cabinet cell at {p}");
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
                for (int x = 0; x < bounds.Width; x++)
                for (int y = 0; y < bounds.Height; y++)
                    old[x, y].Restore(Main.tile[bounds.X + x, bounds.Y + y]);
        }
    }

    public override void PostUpdateEverything()
    {
        const SkyAiKind kind = SkyAiKind.Neon;
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.gameMenu && Main.netMode != NetmodeID.Server ||
            !IsSiteOpen(kind) || BossType(kind) <= 0)
            return;
        foreach (Player p in Main.ActivePlayers)
            if (SkyAiEncounterSystem.Alive(p) && Admitted(p, kind))
            {
                EnsureGuard(kind, Centers[(int)kind]);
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
        if (!IsSiteOpen(k) || type <= 0 || Main.netMode == NetmodeID.MultiplayerClient)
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
