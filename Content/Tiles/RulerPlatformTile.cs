using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles;

public sealed class RulerPlatformTile : NotebookTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileSolid[Type] = Main.tileSolidTop[Type] = true;
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        Main.tileTable[Type] = Main.tileLighted[Type] = true;
        TileID.Sets.Platforms[Type] = TileID.Sets.DisableSmartCursor[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsDoor);
        AdjTiles = [TileID.Platforms];
        DustType = DustID.WoodFurniture;
        AddMapEntry(new Color(217, 186, 115), CreateMapEntryName());

        TileObjectData data = TileObjectData.newTile;
        data.CoordinateWidth = 16;
        data.CoordinateHeights = [16];
        data.CoordinatePadding = 2;
        data.StyleHorizontal = true;
        data.StyleWrapLimit = data.StyleMultiplier = 27;
        data.UsesCustomCanPlace = false;
        Main.tileLavaDeath[Type] = data.LavaDeath = true;
        TileObjectData.addTile(Type);
    }

    public override void PostSetDefaults() => Main.tileNoSunLight[Type] = false;
}
