using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

// Only station fixtures are immutable. Player blocks of any material remain
// removable, even when they share a row or a supporting face with the station.
public sealed class SeaConstruction : ModSystem
{
    public override void Load()
    {
        On_Wiring.DeActive += Deactivate;
        On_WorldGen.PlaceActuator += PlaceActuator;
        On_WorldGen.ReplaceTile += Replace;
        On_WorldGen.paintTile += Paint;
        On_WorldGen.paintCoatTile += Coat;
    }

    public override void Unload()
    {
        On_Wiring.DeActive -= Deactivate;
        On_WorldGen.PlaceActuator -= PlaceActuator;
        On_WorldGen.ReplaceTile -= Replace;
        On_WorldGen.paintTile -= Paint;
        On_WorldGen.paintCoatTile -= Coat;
    }

    private static bool Fixture(int x, int y)
    {
        if (!SeaVisit.Inside || !WorldGen.InWorld(x, y)) return false;
        Tile tile = Main.tile[x, y];
        return tile.HasTile && TileLoader.GetTile(tile.TileType) is SeaFixture;
    }

    // Actuators can bypass CanKillTile, and direct replacement doesn't always
    // consult the tool's CanReplace check (notably on a receiving peer).
    private static void Deactivate(On_Wiring.orig_DeActive orig, int x, int y)
    {
        if (!Fixture(x, y)) orig(x, y);
    }

    private static bool PlaceActuator(On_WorldGen.orig_PlaceActuator orig, int x, int y) =>
        !Fixture(x, y) && orig(x, y);

    private static bool Replace(On_WorldGen.orig_ReplaceTile orig, int x, int y, ushort type, int style) =>
        !Fixture(x, y) && orig(x, y, type, style);

    private static bool Paint(On_WorldGen.orig_paintTile orig, int x, int y, byte paint, bool broadcast) =>
        !Fixture(x, y) && orig(x, y, paint, broadcast);

    private static bool Coat(On_WorldGen.orig_paintCoatTile orig, int x, int y, byte coating, bool broadcast) =>
        !Fixture(x, y) && orig(x, y, coating, broadcast);
}
