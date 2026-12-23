using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.SkyOre;

public sealed class AetherglintOreTile : ModTile
{
    public override string LocalizationCategory => "SkyOre.Tiles";

    public override void SetStaticDefaults()
    {
        TileID.Sets.Ore[Type] = true;
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileSpelunker[Type] = true;
        Main.tileOreFinderPriority[Type] = 605;
        Main.tileShine2[Type] = true;
        Main.tileShine[Type] = 975;
        MinPick = 100;
        MineResist = 2f;
        DustType = DustID.Platinum;
        HitSound = SoundID.Tink;
        AddMapEntry(new Color(157, 232, 255), CreateMapEntryName());
    }
}
