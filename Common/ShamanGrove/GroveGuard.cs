using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.ShamanGrove;

// Grove rooms have no harbour repair service. Keep the shell and the landing
// surfaces intact, while still allowing removal of objects above a threshold.
public sealed class GroveGuard : GlobalTile
{
    public override void Load()
    {
        On_Wiring.DeActive += Deactivate;
        On_Wiring.ReActive += Reactivate;
    }

    public override void Unload()
    {
        On_Wiring.DeActive -= Deactivate;
        On_Wiring.ReActive -= Reactivate;
    }

    private static void Deactivate(On_Wiring.orig_DeActive orig, int x, int y)
    {
        if (!Reserved(x, y, false))
            orig(x, y);
    }

    private static void Reactivate(On_Wiring.orig_ReActive orig, int x, int y)
    {
        if (!Reserved(x, y, false))
            orig(x, y);
    }

    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) => !Reserved(i, j, false);
    public override bool Slope(int i, int j, int type) => !Reserved(i, j, false);
    public override bool CanPlace(int i, int j, int type) => !Reserved(i, j, true);
    public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => !Reserved(i, j, true);

    private static bool Reserved(int x, int y, bool placing)
    {
        if (WorldGen.gen || x < Grove.West || x >= 5600 || !HarborMap.Active || !HarborSystem.HasGrove)
            return false;
        if (GroveResident.OnRoute(x, y, placing))
            return true;
        if (y < 500)
        {
            int id = HarborRooms.RoomAt(x, y);
            if (id < HarborMap.Count)
                return false;
            Rectangle hall = Grove.Interior(id);
            hall.Inflate(-5, -5);
            return !hall.Contains(x, y) ||
                Grove.Treehouse(id) && hall.Bottom - y > Grove.Building(id).Ceiling(x - hall.Center.X) ||
                id == Grove.Secret &&
                Math.Abs(x - Grove.Altar.X) <= 3 && y >= Grove.Altar.Y - (placing ? 4 : 0);
        }
        if (y < Grove.Deck - 5 || y > HarborMap.Ground)
            return false;
        bool At(Point p) => Math.Abs(x - p.X) <= 3 && y <= p.Y && y >= p.Y - (placing ? 5 : 0);
        if (At(Grove.Pier))
            return true;
        for (int id = HarborMap.Count; id <= Grove.Secret; id++)
            if (At(Grove.Door(id)))
                return true;
        return false;
    }
}
