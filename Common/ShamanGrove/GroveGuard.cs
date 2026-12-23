using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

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
    public override bool CanPlace(int i, int j, int type) => Allowed(i, j, type);
    public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => Allowed(i, j, tileTypeBeingPlaced);

    private static bool Allowed(int x, int y, int type)
    {
        if (Reserved(x, y, true))
            return false;
        if (!WorldGen.gen && Grove.Active && TileLoader.GetTile(type) is HarborFurniture)
        {
            var data = TileObjectData.GetTileData(type, 0);
            for (int dx = 0; dx < data.Width; dx++)
            for (int dy = 0; dy < data.Height; dy++)
                if (Reserved(x + dx - data.Origin.X, y + dy - data.Origin.Y, true))
                    return false;
        }
        return true;
    }

    private static bool Reserved(int x, int y, bool placing)
    {
        if (WorldGen.gen || !Grove.Active || y >= 500 && !Grove.InRegion(x))
            return false;
        if (GroveResident.OnRoute(x, y, placing))
            return true;
        if (y < 500)
        {
            int id = HarborRooms.RoomAt(x, y);
            if (id is < HarborMap.Count or > Grove.Secret)
                return false;
            Rectangle hall = Grove.Interior(id);
            hall.Inflate(-5, -5);
            return !hall.Contains(x, y) ||
                Grove.Treehouse(id) && hall.Bottom - y > Grove.Building(id).Ceiling(x - hall.Center.X) ||
                id == Grove.Secret &&
                Math.Abs(x - Grove.Altar.X) <= 3 && y >= Grove.Altar.Y - (placing ? 4 : 0);
        }
        if (y > HarborMap.Ground && y <= HarborMap.Ground + 58 && Grove.Village(x) &&
            Main.tile[x, y] is { HasTile: true, TileType: TileID.LivingWood })
        {
            int d = y - HarborMap.Ground;
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 9; i++)
                if (Math.Abs(x - Grove.Center - Grove.Root(side, i, d)) <= (58 - d) / 15)
                    return true;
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

// WorldGen.ReplaceWall bypasses KillWall, including when swapping with a vanilla wall.
public sealed class GroveWallGuard : GlobalWall
{
    public override void Load() => On_WorldGen.ReplaceWall += Replace;
    public override void Unload() => On_WorldGen.ReplaceWall -= Replace;

    private static bool Replace(On_WorldGen.orig_ReplaceWall orig, int x, int y, ushort targetWall) =>
        !Reserved(x, y) && orig(x, y, targetWall);

    public override void KillWall(int i, int j, int type, ref bool fail) => fail |= Reserved(i, j);
    public override bool CanExplode(int i, int j, int type) => !Reserved(i, j);

    private static bool Reserved(int x, int y)
    {
        if (WorldGen.gen || !Grove.Active || y >= 500 && !Grove.InRegion(x))
            return false;
        if (y < 500)
        {
            int id = HarborRooms.RoomAt(x, y);
            if (id is < HarborMap.Count or > Grove.Secret)
                return false;
            if (id == Grove.Secret)
                return true;
            Point entry = Grove.Entry(id);
            Grove.House house = Grove.Building(id);
            int dx = x - entry.X, h = entry.Y - y;
            return h <= 0 || Math.Abs(dx) > house.Span / 2 || h >= house.Ceiling(dx) ||
                Math.Abs(dx) <= 3 && h <= 8;
        }
        return y < HarborMap.Ground && Grove.Structure.Value.ContainsKey(new(x - Grove.Center, y));
    }
}
