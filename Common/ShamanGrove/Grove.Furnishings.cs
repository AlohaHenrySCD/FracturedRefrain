using FracturedRefrain.Content.Tiles.ShamanGrove;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Harbor.HarborMap;
using static Terraria.ModLoader.ModContent;

namespace FracturedRefrain.Common.ShamanGrove;

internal static partial class Grove
{
    // The platform plank is ten pixels deep. Seat the chain against the
    // underside, with the same offset for every cell and both switch states.
    internal static int HangingOffset(int x, int y, int width)
    {
        var origin = TileObjectData.TopLeft(x, y);
        if (!WorldGen.InWorld(origin.X + width / 2, origin.Y - 1))
            return 0;
        Tile above = Main.tile[origin.X + width / 2, origin.Y - 1];
        return above.HasUnactuatedTile && TileID.Sets.Platforms[above.TileType] &&
            above.Slope == SlopeType.Solid ? -6 : 0;
    }

    // The same lower-left boundary works for floor, wall and ceiling anchors.
    private static bool Install(int left, int bottom, int type, int direction = -1)
    {
        var data = TileObjectData.GetTileData(type, 0);
        return TileObject.CanPlace(left + data.Origin.X, bottom - data.Height + data.Origin.Y,
            type, 0, direction, out var placement) && TileObject.Place(placement);
    }

    private static void FurnishStreet()
    {
        for (int id = Count; id < Secret; id++)
        {
            var door = Door(id);
            foreach (int side in new[] { -1, 1 })
            {
                Install(door.X + side * 5 - 1, door.Y - 5, TileType<GroveLanternTile>());
                if (id is 15 or 18)
                {
                    Install(door.X + side * 10 - 1, door.Y - (id == 15 ? 8 : 14), TileType<GroveLanternTile>());
                    Install(door.X + side * (id == 15 ? 22 : 17) - 1, door.Y - 7, TileType<GroveBannerTile>());
                }
            }
            if (id is 15 or 18)
                Install(door.X - 2, door.Y - (id == 15 ? 12 : 15), TileType<GroveMaskTile>());
            if (id == 14)
                Install(door.X - 18, door.Y - 6, TileType<GroveBannerTile>());
        }
        Install(Fire.X - 2, Ground, TileType<GroveHearthTile>());
        Install(Pier.X + 5, Ground, TileType<GroveTotemTile>());
        Install(Center - 72, Ground, TileType<GroveShelfTile>());
        Install(Center + 56, Ground, TileType<GroveLogsTile>());
        foreach (int side in new[] { -1, 1 })
        {
            Install(Center + side * 118 - 2, Ground, TileType<GroveBenchTile>());
            Install(Center + side * 126 - 1, Ground, TileType<GroveTotemTile>());
            Install(Center + side * 83 - 2, Deck, TileType<GroveBenchTile>());
            Install(Center + side * 90 - 1, Deck + 7, TileType<GroveBannerTile>());
            Install(Center + side * 81 - 2, Deck - 14, TileType<GroveMaskTile>());
            Install(Center + side * 76 - 1, Deck - 9, TileType<GroveLanternTile>());
            Install(Center + side * 77 - 1, Ground - 67, TileType<GroveLanternTile>());
            foreach (int offset in new[] { 107, 114, 131, 148 })
                Install(Center + side * offset - 1, Ground, TileType<GroveHerbsTile>());
            foreach (int offset in new[] { 101, 111, 122, 145 })
                Install(Center + side * offset - 1, Ground, TileType<GroveFungusTile>());
        }
        for (int dx = -28; dx <= 28; dx += 7)
            Install(Center + dx - 1, Deck + 5, TileType<GroveLanternTile>());

        if (DeepForest)
        {
            // Isolated markers break up the longer ridges between crossings.
            foreach (int x in new[] { 6520, 6679, 6866, 7331, 7500, 7600 })
                for (int i = x; i < x + 12; i++)
                    if (Install(i, Surface(i), TileType<GroveTotemTile>()))
                        break;
        }

        // Find short level patches on either bank without flattening spawn terrain.
        foreach (var (left, right, _) in Pools)
        foreach (int side in new[] { -1, 1 })
        {
            int edge = side < 0 ? left : right;
            int distance = 0;
            int[] plants = [TileType<GroveReedsTile>(), TileType<GroveStumpTile>(),
                TileType<GroveFungusTile>(), TileType<GroveHerbsTile>()];
            if (DeepForest && (edge + side) % 3 != 0)
                (plants[1], plants[2]) = (plants[2], plants[1]);
            foreach (int type in plants)
            {
                int width = TileObjectData.GetTileData(type, 0).Width;
                for (; distance < 16; distance++)
                {
                    int x = edge + side * distance;
                    int start = side < 0 ? x - width + 1 : x;
                    if (Village(start) || Village(start + width - 1) || !Forest(start) || !Forest(start + width - 1))
                        break;
                    if (Surface(x) <= Ground && Install(start, Surface(x), type))
                    {
                        distance += width + 1;
                        break;
                    }
                }
            }
        }
    }
}
