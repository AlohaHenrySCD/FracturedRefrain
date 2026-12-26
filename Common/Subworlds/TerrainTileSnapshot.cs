using Terraria;

namespace FracturedRefrain.Common.Subworlds;

// A Tile is just a handle into the world. Keep every backing value, including unused frame bits.
internal readonly record struct TerrainTileSnapshot(TileTypeData Type, WallTypeData Wall, TileWallWireStateData State,
    LiquidData Liquid, TileWallBrightnessInvisibilityData Coatings)
{
    public TerrainTileSnapshot(Tile t) : this(t.Get<TileTypeData>(), t.Get<WallTypeData>(), t.Get<TileWallWireStateData>(),
        t.Get<LiquidData>(), t.Get<TileWallBrightnessInvisibilityData>()) { }

    public void Restore(Tile t)
    {
        t.Get<TileTypeData>() = Type;
        t.Get<WallTypeData>() = Wall;
        t.Get<TileWallWireStateData>() = State;
        t.Get<LiquidData>() = Liquid;
        t.Get<TileWallBrightnessInvisibilityData>() = Coatings;
    }
}
