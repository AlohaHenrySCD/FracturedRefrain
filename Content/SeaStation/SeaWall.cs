using FracturedRefrain.Common.SeaStation;
using Terraria;
namespace FracturedRefrain.Content.SeaStation;

public sealed class SeaWall : SeaFixture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileSolid[Type] = true;
    }
}
