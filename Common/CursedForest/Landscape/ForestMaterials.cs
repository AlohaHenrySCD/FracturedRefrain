using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestBark : ModTile
{
    public override string LocalizationCategory => "ForestLandscape.Tiles";
    public override string Texture => $"Terraria/Images/Tiles_{TileID.LivingWood}";

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = Main.tileBlockLight[Type] = Main.tileLighted[Type] = true;
        DustType = DustID.WoodFurniture;
        AddMapEntry(new Color(104, 58, 49), CreateMapEntryName());
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        // Keep very thick trunks just legible in their unlit cores. Actuation
        // also darkens the sprite to 40 percent in the vanilla tile renderer.
        (r, g, b) = ForestWorld.Fighting ? (.20f, .15f, .29f) : (.32f, .19f, .15f);
    }
}

public sealed class ForestHeartwood : ModWall
{
    public override string LocalizationCategory => "ForestLandscape.Walls";
    public override string Texture => $"Terraria/Images/Wall_{WallID.LivingWood}";

    public override void SetStaticDefaults() => AddMapEntry(new Color(82, 49, 45), CreateMapEntryName());

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (ForestWorld.Fighting)
            (r, g, b) = (.17f, .14f, .27f);
        else if (j >= WaterLine)
            (r, g, b) = ForestWorld.Resolved ? (.23f, .54f, .64f) : (.42f, .21f, .75f);
        else
            (r, g, b) = (.39f, .28f, .24f);
    }
}

public sealed class ForestVine : ModTile
{
    public override string LocalizationCategory => "ForestLandscape.Tiles";
    public override string Texture => $"Terraria/Images/Tiles_{TileID.VineRope}";

    public override void SetStaticDefaults()
    {
        Main.tileRope[Type] = true;
        DustType = DustID.Grass;
        AddMapEntry(new Color(168, 165, 67), CreateMapEntryName());
    }
}

public sealed class ForestLantern : ModTile
{
    public override string LocalizationCategory => "ForestLandscape.Tiles";
    public override string Texture => "FracturedRefrain/Content/Tiles/StarSeaPort/PortHarborLantern";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileLighted[Type] = true;
        AddMapEntry(new Color(248, 195, 102), CreateMapEntryName());
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (tile.TileFrameY != 18 || tile.IsActuated)
            return;
        (r, g, b) = tile.TileColor switch
        {
            PaintID.CyanPaint => (.35f, 1.15f, 1.20f),
            PaintID.PurplePaint when ForestWorld.Cursed => (.73f, .31f, 1.12f),
            _ => (1.12f, .76f, .37f)
        };
    }
}
