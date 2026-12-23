using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using static FracturedRefrain.Common.SteelShudder.SteelMap;

namespace FracturedRefrain.Common.SteelShudder;

public sealed class SteelGuard : GlobalTile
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
    public override bool CanExplode(int i, int j, int type) => !Reserved(i, j, false);
    public override bool Slope(int i, int j, int type) => !Reserved(i, j, false);
    public override bool CanPlace(int i, int j, int type) => !Reserved(i, j, true);
    public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => !Reserved(i, j, true);

    private static bool Reserved(int x, int y, bool placing)
    {
        if (WorldGen.gen || x >= PierEnd || !HarborSystem.HasSteel || !HarborMap.Active)
            return false;
        bool At(Point p) => Math.Abs(x - p.X) <= 6 && y <= p.Y && y >= p.Y - (placing ? 5 : 0);
        if (y < 500)
        {
            int id = SteelRooms.RoomAt(x, y);
            return id >= 0 && (!SteelRooms.Hall(id).Contains(x, y) || At(SteelRooms.Entry(id)));
        }
        if (x < Coast || y < Walkway - 5 || y > HarborMap.Ground)
            return false;
        if (At(Pier) || x >= Quay && y == HarborMap.Ground ||
            x is >= RailLeft and < RailRight && y == Rail ||
            x is >= WalkLeft and < WalkRight && y == Walkway)
            return true;
        int rise = HarborMap.Ground - y;
        if (rise > 0 && rise <= HarborMap.Ground - Walkway &&
            (x == StairX(1, rise) || x == StairX(-1, rise)))
            return true;
        for (int id = SteelRooms.First; id <= SteelRooms.Last; id++)
            if (At(SteelRooms.Door(id)))
                return true;
        return false;
    }
}
