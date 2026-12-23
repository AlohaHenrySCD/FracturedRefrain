using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.ShamanGrove;

public abstract class GroveWall(ushort fallback, Color color, bool translucent = false) : ModWall
{
    internal Color MapColor => color;

    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = true;
        Main.wallLight[Type] = translucent;
        VanillaFallbackOnModDeletion = fallback;
        DustType = fallback switch
        {
            WallID.Glass => DustID.Glass,
            WallID.GraniteBlock => DustID.Stone,
            _ => DustID.WoodFurniture
        };
        AddMapEntry(color, Language.GetText($"Mods.FracturedRefrain.Walls.{Name}.MapEntry"));
    }

    // Vary the three swatches without disturbing the engine's edge and centre masks.
    internal static int Variant(int i, int j) => (int)((uint)(i * 73856093 ^ j * 19349663) % 3);

    public override bool WallFrame(int i, int j, bool randomizeFrame, ref int style, ref int frameNumber)
    {
        frameNumber = Variant(i, j);
        return true;
    }
}

public abstract class GrovePanel<T> : ModItem where T : GroveWall
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 400;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableWall(ModContent.WallType<T>());
        Item.width = Item.height = 24;
        Item.value = Item.buyPrice(copper: 15);
    }
}
