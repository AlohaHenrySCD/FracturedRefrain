using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GroveRoadTile : ModTile
{
    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = Main.tileBlockLight[Type] = true;
        DustType = DustID.Stone;
        VanillaFallbackOnModDeletion = TileID.Stone;
        AddMapEntry(new Color(117, 104, 77));
    }
}
