using FracturedRefrain.Content.SeaStation;
using Terraria;
using Terraria.ModLoader;
using static FracturedRefrain.Common.SeaStation.SeaVisit;

namespace FracturedRefrain.Common.SeaStation;

internal static class SeaLayout
{
    internal static void Build()
    {
        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient) return;
        ushort stone = (ushort)ModContent.TileType<SeaWall>();
        for (int i = Center - 112; i < Center + 112; i++)
        {
            Tile tile = Main.tile[i, Deck];
            tile.ResetToType(stone);
            tile.TileFrameX = (short)(18 * (i % 8));
        }
        Place<SeaLamp>(-101, 4, 10);
        Place<SeaCanopy>(-81, 35, 11);
        Place<SeaBench>(-67, 7, 3);
        Place<SeaBoard>(-45, 6, 4);
        Place<SeaLamp>(-34, 4, 10);
        Place<SeaSignal>(-24, 6, 12);
        Place<SeaSteps>(55, 3, 4);
        Place<SeaCabin>(58, 12, 12);
        Place<SeaLamp>(87, 4, 10);
    }

    private static void Place<T>(int left, int width, int height) where T : ModTile
    {
        ushort type = (ushort)ModContent.TileType<T>();
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
        {
            Tile tile = Main.tile[Center + left + x, Deck - height + y];
            tile.ResetToType(type);
            tile.TileFrameX = (short)(x * 18);
            tile.TileFrameY = (short)(y * 18);
        }
    }
}
