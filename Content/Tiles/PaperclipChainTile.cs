using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Tiles;

public sealed class PaperclipChainTile : NotebookTile
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        // Leave frameImportant off so TileFrame joins ropes through platforms.
        Main.tileRope[Type] = true;
        DustType = DustID.Silver;
        HitSound = SoundID.Tink;
        AddMapEntry(new Color(159, 175, 193), CreateMapEntryName());
    }
}
