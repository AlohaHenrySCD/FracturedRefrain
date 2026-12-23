using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GrovePlatformTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileSolidTop[Type] = Main.tileSolid[Type] = true;
        Main.tileNoAttach[Type] = Main.tileTable[Type] = Main.tileLavaDeath[Type] = true;
        TileID.Sets.Platforms[Type] = TileID.Sets.DisableSmartCursor[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsDoor);
        DustType = DustID.WoodFurniture;
        VanillaFallbackOnModDeletion = TileID.Platforms;
        AdjTiles = [TileID.Platforms];
        AddMapEntry(new Color(167, 107, 57));

        // WorldGen picks one of 27 connected, end and sloping frames.
        var data = TileObjectData.newTile;
        data.CoordinateHeights = [16];
        data.CoordinateWidth = 16;
        data.CoordinatePadding = 2;
        data.StyleHorizontal = data.LavaDeath = true;
        data.StyleMultiplier = data.StyleWrapLimit = 27;
        data.UsesCustomCanPlace = false;
        TileObjectData.addTile(Type);
    }

    public override void PostSetDefaults() => Main.tileNoSunLight[Type] = false;
}
