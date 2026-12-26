using System;
using FracturedRefrain.Common.CursedForest.Landscape;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private const int Heart = (Root + Mask) / 2;
    private static ushort TileOf<T>() where T : ModTile => (ushort)ModContent.TileType<T>();
    private static ushort WallOf<T>() where T : ModWall => (ushort)ModContent.WallType<T>();
    private static ushort Bark => TileOf<ForestBark>();
    private static ushort Deck => TileOf<ForestDeck>();
    private static ushort Heartwood => WallOf<ForestHeartwood>();

    internal static void Generate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.maxTilesX != Width || Main.maxTilesY != Height)
            return;

        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
                Main.tile[x, y].ClearEverything();
            Soil(x);
        }

        Grove();
        Gate(West, 8);
        Gate(East, 6);
        RootChamber();
        Climb();
        Hamlet();
        Marsh();
        Outposts();
        BuildGarden();
        Undergrowth();
        BuildPrologue();
        BuildFerry();
        BuildStag();
        BuildCrown();
        BuildVigil();
        Playhouse();
        ForestChimes.PlaceAll();

        // Keep the deep solid fill out of the framing pass.
        for (int x = 6; x < Width - 6; x++)
            for (int y = Sky - 50; y < PoolBottom + 28; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile)
                    WorldGen.TileFrame(x, y, resetFrame: true);
                if (t.WallType != WallID.None)
                    Framing.WallFrame(x, y, resetFrame: true);
            }
        ApplyState();
    }

    internal static void ApplyState()
    {
        bool fight = ForestWorld.Fighting, open = ForestWorld.Resolved;
        // WorldGen.IsRope ignores actuation. This vine exists only in the hollow.
        Main.tileRope[TileOf<ForestVine>()] = !fight;
        ushort duff = TileOf<ForestDuff>(), loam = TileOf<ForestLoam>();
        for (int x = West - 80; x <= East + 80; x++)
            for (int y = Sky - 50; y <= WaterLine + 4; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType == duff || t.TileType == loam || t.TileType is TileID.Grass or TileID.Dirt)
                    continue;
                if (x > TunnelLeft && x < TunnelRight && y == WaterLine - 1)
                {
                    t.IsActuated = t.IsTileInvisible = !open;
                    continue;
                }
                bool gate = (Math.Abs(x - West) <= 8 || Math.Abs(x - East) <= 6)
                    && y >= Floor - 12 && t.TileType == Bark;
                t.IsActuated = fight || (open && gate);
            }
        ApplyFerry();
        ApplyStag();
        ApplyCrown();
        SetSpringWater(!fight && ForestCrown.Open);
    }

    private static int Surface(int x)
    {
        if (x >= TunnelLeft && x <= TunnelRight)
            return Math.Min(PoolBottom, WaterLine + Math.Min(x - TunnelLeft, TunnelRight - x));
        if (x >= 1080 && x <= 1156)
            return Floor + Math.Min(13, Math.Min(x - 1080, 1156 - x));
        foreach (int pool in Pools)
        {
            int depth = 14 - Math.Abs(x - pool);
            if (depth > 0)
                return Floor + Math.Min(4 + pool % 3, depth);
        }
        foreach (int ridge in Ridges)
        {
            int distance = Math.Abs(x - ridge);
            if (distance < 16)
                return Floor - (18 - distance) / (ridge % 3 + 4);
        }
        return Floor;
    }

    private static readonly int[] Pools = [493, 690, 935, 1284];
    private static readonly int[] Ridges = [457, 531, 650, 732, 900, 985, 1255, 1320];

    private static void Soil(int x)
    {
        int ground = Surface(x);
        int bed = ground + 11 + (int)(Math.Sin(x * .17) * 3 + Math.Cos(x * .48) * 1.5);
        ushort shale = TileOf<ForestShale>(), loam = TileOf<ForestLoam>(), turf = TileOf<ForestDuff>();
        for (int y = ground; y < Height; y++)
        {
            Tile t = Main.tile[x, y];
            t.HasTile = true;
            t.TileType = y >= bed ? shale : y == ground && ground <= Floor ? turf : loam;
        }
        for (int y = WaterLine; y < ground; y++)
            Water(x, y);

        Tile bank = Main.tile[x, ground];
        if (Surface(x + 1) > ground)
            bank.Slope = SlopeType.SlopeDownLeft;
        else if (Surface(x - 1) > ground)
            bank.Slope = SlopeType.SlopeDownRight;
    }

    private static Tile Block(int x, int y, ushort type)
    {
        Tile t = Main.tile[x, y];
        t.HasTile = true;
        t.TileType = type;
        t.TileFrameX = t.TileFrameY = 0;
        return t;
    }

    private static void Wall(int x, int y, ushort type)
    {
        Tile t = Main.tile[x, y];
        t.WallType = type;
    }

    private static void Water(int x, int y)
    {
        Tile t = Main.tile[x, y];
        t.LiquidType = LiquidID.Water;
        t.LiquidAmount = byte.MaxValue;
    }

    // Fixtures use bottom center as their anchor and have 2 px gutters.
    // Reject a whole prop on overlap, including the transparent cells.
    private static bool Prop<T>(int x, int floor, int style = 0) where T : ForestFixture
    {
        T prop = ModContent.GetInstance<T>();
        int left = x - prop.Width / 2, top = floor - prop.Height;
        for (int i = 0; i < prop.Width; i++)
            for (int j = 0; j < prop.Height; j++)
                if (Main.tile[left + i, top + j].HasTile)
                    return false;
        for (int i = 0; i < prop.Width; i++)
            for (int j = 0; j < prop.Height; j++)
            {
                Tile t = Block(left + i, top + j, (ushort)prop.Type);
                t.TileFrameX = (short)((i + style * prop.Width) * 18);
                t.TileFrameY = (short)(j * 18);
            }
        return true;
    }

    private static void Clear(int left, int right, int top, int floor)
    {
        for (int x = left; x <= right; x++)
            for (int y = top; y < floor; y++)
                Main.tile[x, y].ClearTile();
    }
}
