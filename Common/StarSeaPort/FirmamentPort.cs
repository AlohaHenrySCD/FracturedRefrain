using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.StarSeaPort;

internal static class FirmamentPort
{
    internal const int Plaza = 1595, Street = 1048, Sea = 1054;
    internal static bool Active => SkyAiWorldSystem.InSky && ShatteredFirmamentSystem.TerrainVersion >= 6;
    internal const int West = 340, East = 2660, Loop = 160, Floor = 1200;
    internal static bool EndlessSea => Active && ShatteredFirmamentSystem.TerrainVersion >= 7;
    internal static bool HasShipyard => Active && ShatteredFirmamentSystem.TerrainVersion >= 8;
    internal static readonly Point Market = new(1395, Street - 27);
    internal static readonly Point Inn = new(1380, 378), Council = new(1567, 378), Studio = new(1760, 378);
    internal static readonly Point HallDoor = new(26, 20);
    internal static readonly Point RegistryDoor = new(1576, -4), OfficeDoor = new(1647, -4);
    internal static readonly Point SummitDoor = new(1639, -40), YardDoor = new(1933, -4);
    internal static readonly Point Grade = new(0, Street);
    internal static readonly PortSite[] Sites =
    [
        new(Market, Inn, facade: true, links:
        [
            Market + new Point(69, 23), Inn + HallDoor,
            Market + new Point(69, 14), Market + new Point(69, 5)
        ]),
        new(Grade, Council, links:
        [
            Grade + RegistryDoor, Council + HallDoor,
            Grade + OfficeDoor, Grade + SummitDoor
        ]),
        new(Grade, Studio, links: [Grade + YardDoor, Studio + HallDoor])
    ];

    // Disjoint rectangles include the framing halo. The sea stops west of even
    // the westernmost legal altar. The hall band is south of all arcade shells.
    private static readonly Rectangle Basin = new(8, 1024, 2775, 201);
    private static readonly Rectangle City = new(1132, 928, 925, 96);
    private static readonly Rectangle[] Regions = [Basin, City, HallArea(0), HallArea(1), HallArea(2)];

    private static Rectangle HallArea(int index)
    {
        Rectangle r = Sites[index].Inside;
        r.Inflate(2, 2);
        return r;
    }

    internal static readonly Rectangle TownBounds = new(1128, 920, 935, 145);
    internal static bool InTown(Point p) => Active && TownBounds.Contains(p);

    private static bool IsDefaultV5Cloud(int x, int y, Tile t) =>
        (y == 1170 && Math.Abs(x - 1600) <= 5 || y == 1171 && Math.Abs(x - 1600) <= 3) &&
        t.HasTile && t.TileType == TileID.Cloud && !t.IsHalfBlock && t.Slope == SlopeType.Solid &&
        t.WallType == WallID.None && t.LiquidAmount == 0 && !t.HasActuator &&
        !t.RedWire && !t.BlueWire && !t.GreenWire && !t.YellowWire &&
        t.TileColor == PaintID.None && t.WallColor == PaintID.None;

    private static bool Empty(Rectangle area, bool allowV5Cloud = false)
    {
        foreach (Chest chest in Main.chest)
            if (chest != null && area.Intersects(new Rectangle(chest.x, chest.y, 2, 2)))
                return false;
        foreach (Point16 point in TileEntity.ByPosition.Keys)
            if (area.Contains(point.X, point.Y))
                return false;
        for (int x = area.Left; x < area.Right; x++)
        for (int y = area.Top; y < area.Bottom; y++)
        {
            Tile t = Main.tile[x, y];
            if (allowV5Cloud && IsDefaultV5Cloud(x, y, t))
                continue;
            if (t.HasTile || t.WallType != WallID.None || t.LiquidAmount != 0 || t.HasActuator ||
                t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.TileColor != PaintID.None || t.WallColor != PaintID.None)
                return false;
        }
        return true;
    }

    internal static bool TryBuild(bool existing)
    {
        if (!SkyAiWorldSystem.InSky || Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        if (existing && (ShatteredFirmamentSystem.TerrainVersion != 5 || SkyAiWorldSystem.HasLegacySites ||
            GlitchAltarSystem.HasLegacyAltar || StarSeaPortProtoWorldSystem.Sites.Count > 0))
            return false;
        if (!Array.TrueForAll(Regions, area => Empty(area, existing)))
        {
            ModContent.GetInstance<ShatteredFirmamentSystem>().Mod.Logger.Warn("Thousand Sails skipped: occupied site.");
            return false;
        }

        // A visually empty cell can still contain coating or frame bits. Keep
        // the raw cell values in memory only for the duration of generation.
        var before = Array.ConvertAll(Regions, Capture);
        try
        {
            if (existing)
            {
                for (int dx = -5; dx <= 5; dx++)
                {
                    Main.tile[1600 + dx, 1170].ClearTile();
                    if (Math.Abs(dx) <= 3)
                        Main.tile[1600 + dx, 1171].ClearTile();
                }
            }
            StarSeaPortPrototypeBuilder.BuildPort();
            BuildBasin();
            foreach (Rectangle area in Regions)
                Frame(area);
            Validate();
        }
        catch (Exception ex)
        {
            for (int i = 0; i < Regions.Length; i++)
            {
                Rectangle area = Regions[i];
                for (int x = 0; x < area.Width; x++)
                for (int y = 0; y < area.Height; y++)
                    before[i][x, y].Restore(Main.tile[area.Left + x, area.Top + y]);
            }
            ModContent.GetInstance<ShatteredFirmamentSystem>().Mod.Logger.Warn("Rolled back Thousand Sails.", ex);
            return false;
        }

        Main.worldSurface = 1150;
        Main.rockLayer = 1190;
        Main.spawnTileX = Plaza;
        Main.spawnTileY = Street;
        return true;
    }

    private static TerrainTileSnapshot[,] Capture(Rectangle area)
    {
        var cells = new TerrainTileSnapshot[area.Width, area.Height];
        for (int x = 0; x < area.Width; x++)
        for (int y = 0; y < area.Height; y++)
            cells[x, y] = new TerrainTileSnapshot(Main.tile[area.Left + x, area.Top + y]);
        return cells;
    }

    private static void Validate()
    {
        foreach (PortSite site in Sites)
        foreach (Point door in site.Doors)
        {
            if (!PortPassage.Intact(door))
                throw new InvalidOperationException($"Incomplete port door at {door}");
            for (int x = door.X; x < door.X + 3; x++)
                if (!WorldGen.SolidTile(x, door.Y + 4))
                    throw new InvalidOperationException($"Missing port threshold at {door}");
        }
        for (int x = Plaza - 2; x <= Plaza + 2; x++)
        {
            if (!WorldGen.SolidTile(x, Street))
                throw new InvalidOperationException("Missing plaza floor");
            for (int y = Street - 4; y < Street; y++)
                if (Main.tile[x, y].HasTile || Main.tile[x, y].LiquidAmount > 0)
                    throw new InvalidOperationException("Blocked plaza spawn");
        }
        if (!Empty(ShipyardCanvas.Bounds))
            throw new InvalidOperationException("Obstructed shipyard canvas");
        for (int x = 2010; x <= 2051; x++)
        for (int y = Sea - 4; y < Sea; y++)
            if (WorldGen.SolidTile(x, y))
                throw new InvalidOperationException($"Blocked dock at {x},{y}");
    }

    // Keep landmarks and their silhouettes out of both copies of each current.
    internal static readonly int[] Reefs = [810, 926, 2096, 2152, 2206];

    internal static int Bed(int x)
    {
        double phase = x % Loop * Math.Tau / Loop;
        double waves = 1108 + 9 * Math.Sin(phase) + 3 * Math.Cos(phase * 3) + 2 * Math.Sin(phase * 7);
        double coast = 1108 + 8 * Math.Sin(x * .031) + 4 * Math.Sin(x * .092) + 2 * Math.Sin(x * .32);
        double blend = Math.Clamp(Math.Min(x - 736, 2260 - x) / 64.0, 0, 1);
        int bed = (int)(waves + (coast - waves) * blend);
        foreach (int reef in Reefs)
        {
            int dx = x - reef;
            if (Math.Abs(dx) > 52)
                continue;
            int rise = Math.Abs(dx) * (dx < 0 ? 4 : 3) / 5;
            bed = Math.Min(bed, Sea - 6 - reef % 7 + rise + (int)(1.8 * Math.Sin(dx * .53)));
        }
        return bed;
    }

    private static void BuildBasin()
    {
        ushort rock = (ushort)ModContent.TileType<PortCliffRockBlock>();
        for (int x = 10; x <= 2780; x++)
            for (int y = Bed(x); y <= Floor + 22; y++)
                if (!Main.tile[x, y].HasTile)
                    Main.tile[x, y].ResetToType(rock);
    }

    private static void Frame(Rectangle area)
    {
        for (int x = area.Left; x < area.Right; x++)
        for (int y = area.Top; y < area.Bottom; y++)
        {
            Tile t = Main.tile[x, y];
            if (t.HasTile)
                WorldGen.TileFrame(x, y, true);
            if (t.WallType != WallID.None)
                WorldGen.SquareWallFrame(x, y);
        }
    }
}

public sealed class PortNaturalSpawns : GlobalNPC
{
    // Some bosses use the natural source for their minions outside SpawnNPC.
    // Only collect source-tagged spawns during the actual population pass.
    private static readonly bool[] Natural = new bool[Main.maxNPCs];
    private static bool collecting;

    public override void Load() => On_NPC.SpawnNPC += Filter;
    public override void Unload() => On_NPC.SpawnNPC -= Filter;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (collecting && (uint)npc.whoAmI < Natural.Length)
            Natural[npc.whoAmI] = source is EntitySource_SpawnNPC;
    }

    private static bool EventEnemy(int type) =>
        NPCID.Sets.BelongsToInvasionOldOnesArmy[type] || NPC.GetNPCInvasionGroup(type) != 0 ||
        type is NPCID.Frankenstein or NPCID.SwampThing or NPCID.Vampire or NPCID.VampireBat or NPCID.Eyezor
            or NPCID.Reaper or NPCID.ThePossessed or NPCID.CreatureFromTheDeep or NPCID.Fritz or NPCID.Butcher
            or NPCID.DeadlySphere or NPCID.DrManFly or NPCID.Mothron or NPCID.MothronEgg or NPCID.MothronSpawn
            or NPCID.Psycho or NPCID.Nailhead or NPCID.BloodZombie or NPCID.Drippler or NPCID.TheGroom
            or NPCID.TheBride or NPCID.Clown or NPCID.CorruptBunny or NPCID.CorruptGoldfish or NPCID.CorruptPenguin;

    private static void Filter(On_NPC.orig_SpawnNPC spawn)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !PortRegistry.Any)
        {
            spawn();
            return;
        }
        Array.Clear(Natural);
        collecting = true;
        try { spawn(); }
        finally { collecting = false; }

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!Natural[npc.whoAmI] || npc.friendly || npc.townNPC || npc.CountsAsACritter ||
                NPCID.Sets.CountsAsCritter[npc.type] || npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] ||
                EventEnemy(npc.type) || npc.realLife >= 0 || npc.damage <= 0)
                continue;
            Point p = npc.Bottom.ToTileCoordinates();
            if (!FirmamentPort.InTown(p) && !PortRegistry.InHall(p))
                continue;
            npc.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
        }
    }
}
