using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;

namespace FracturedRefrain.Common.Harbor;

// Wire addresses are shared. The harbour's household, service and damage tables stay local.
internal static class HarborRooms
{
    internal static int Count => HarborSystem.HasSteel ? SteelRooms.Last + 1 : HarborSystem.HasGrove ? Grove.Secret + 1 : HarborMap.Count;
    internal static bool Belongs(int id, int region) => (uint)id < Count &&
        region == (id < HarborMap.Count ? 0 : SteelRooms.Contains(id) ? SteelMap.Region : Grove.Region);
    internal static Point Door(int id) => id < HarborMap.Count ? HarborCity.Door(id) :
        SteelRooms.Contains(id) ? SteelRooms.Door(id) : Grove.Door(id);
    internal static Point Entry(int id) => id < HarborMap.Count ? HarborCity.Entry(id) :
        SteelRooms.Contains(id) ? SteelRooms.Entry(id) : Grove.Entry(id);
    internal static Rectangle Interior(int id) => id < HarborMap.Count ? HarborCity.Interior(id) :
        SteelRooms.Contains(id) ? SteelRooms.Interior(id) : Grove.Interior(id);

    internal static int RoomAt(int x, int y, int margin = 0)
    {
        if (y >= 500)
            return -1;
        if (HarborSystem.HasSteel && x < 2200)
            return SteelRooms.RoomAt(x, y, margin);
        if (HarborSystem.HasGrove && x >= 4300 && x < 5600)
            for (int id = HarborMap.Count; id <= Grove.Secret; id++)
            {
                Rectangle room = Grove.Interior(id);
                room.Inflate(margin, margin);
                if (room.Contains(x, y))
                    return id;
            }
        return HarborCity.RoomAt(x, y, margin);
    }
}
