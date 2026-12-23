using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Harbor;

// A closed room cannot be re-entered to remove a chest from a breach. Keep the
// masonry and doorway free of new furniture; mining the shell is still allowed.
public sealed class HarborRoomGuard : GlobalTile
{
    public override bool CanPlace(int i, int j, int type) => Allowed(i, j, type);
    public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => Allowed(i, j, tileTypeBeingPlaced);

    internal static Rectangle Doorway(Point door) => new(door.X - 3, door.Y - 5, 7, 6);

    private static bool Allowed(int x, int y, int type)
    {
        if (WorldGen.gen || y >= 500 || !HarborMap.Active)
            return true;
        if (HarborArcade.Protected(new Point(x, y)))
            return false;
        int id = HarborRooms.RoomAt(x, y, 5);
        if (id < 0)
            return true;
        Point door = HarborRooms.Entry(id);
        Rectangle footprint = new(x, y, 1, 1);
        if (TileLoader.GetTile(type) is HarborFurniture)
        {
            var data = TileObjectData.GetTileData(type, 0);
            footprint = new(x - data.Origin.X, y - data.Origin.Y, data.Width, data.Height);
        }
        if (footprint.Intersects(Doorway(door)))
            return false;
        if (type == TileID.Platforms || !Main.tileFrameImportant[type])
            return true;
        Rectangle inner = HarborRooms.Interior(id);
        inner.Inflate(-5, -5);
        return inner.Contains(footprint);
    }
}
