using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Walls.SteelShudder;

internal abstract class CityBackground : ModWall
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetStaticDefaults()
    {
        Main.wallHouse[Type] = true;
        Main.wallLight[Type] = this is CurtainGlassBackground;
        AddMapEntry(new Color(107, 134, 158), CreateMapEntryName());
    }
}
