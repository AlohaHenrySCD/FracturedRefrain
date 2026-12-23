using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

// A closed room cannot be re-entered to remove a chest from a breach. Keep the
// masonry and doorway free of new furniture; mining the shell is still allowed.
public sealed class HarborRoomGuard : GlobalTile
{
    public override bool CanPlace(int i, int j, int type) => Allowed(i, j, type);
    public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => Allowed(i, j, tileTypeBeingPlaced);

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
        if (x >= door.X - 3 && x <= door.X + 3 && y >= door.Y - 5 && y <= door.Y)
            return false;
        if (type == TileID.Platforms || !Main.tileFrameImportant[type])
            return true;
        Rectangle inner = HarborRooms.Interior(id);
        inner.Inflate(-5, -5);
        return inner.Contains(x, y);
    }
}
