using FracturedRefrain.Common.CursedForest.Prologue;
using Terraria;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void BuildPrologue()
    {
        // The two sites are flat. Leave the spawn floor, western ridge, bridge
        // over the little pool and the water below the gate untouched.
        const int left = Shore - 22, top = Floor - 26;
        ushort skiff = TileOf<LandfallSkiff>();
        for (int row = 0; row < 26; row++)
        {
            // Follow the outer edges swept by the six sail frames. Keep the
            // empty corners off the map and the fern below the bow intact.
            var (start, end) = row switch
            {
                <= 1 => (11, 22),
                <= 3 => (11, 40),
                4 => (8, 39),
                <= 9 => (7, 37),
                <= 11 => (6, 38),
                <= 13 => (6, 44),
                14 => (2, 44),
                15 => (1, 44),
                >= 24 => (2, 44),
                _ => (0, 44)
            };
            Clear(left + start, left + end, top + row, top + row + 1);
            for (int column = start; column <= end; column++)
            {
                if (row == 21 && column is >= 6 and <= 38 ||
                    row is >= 17 and <= 20 && column is >= 13 and <= 17)
                    continue;
                Tile part = Block(left + column, top + row, skiff);
                part.TileFrameX = (short)(column * 18);
                part.TileFrameY = (short)(row * 18);
            }
        }

        Platform(Shore - 16, Shore + 16, ShoreMemory.DeckY);
        Prop<ShoreMemory>(ShoreMemory.Trunk, ShoreMemory.DeckY);

        Clear(ShoreMemory.Oar - 2, ShoreMemory.Oar + 2, Floor - 4, Floor);
        Prop<ShoreMemory>(ShoreMemory.Oar, Floor, 1);
    }
}
