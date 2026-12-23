using FracturedRefrain.Common.Harbor;
using Terraria;
using Terraria.ID;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles.ShamanGrove;

public sealed class GroveHearthTile() : HarborLight(5, 4, 2)
{
    protected override void Configure(TileObjectData data)
    {
        base.Configure(data);
        AdjTiles = [TileID.Campfire];
    }

    public override void NearbyEffects(int i, int j, bool closer)
    {
        if (!closer && Main.tile[i, j].TileFrameX < Width * Stride)
            Main.SceneMetrics.HasCampfire = true;
    }
}
