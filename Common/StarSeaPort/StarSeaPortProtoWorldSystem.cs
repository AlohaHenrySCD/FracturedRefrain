using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.StarSeaPort;

// V1 stores the two origins. All rectangles and pairs are fixed offsets, so
// the save and WorldData can't disagree about where a door goes.
internal sealed class PortSite(Point shop, Point hall)
{
    internal Point Shop { get; } = shop;
    internal Point Hall { get; } = hall;
    internal Rectangle Lower => new(Shop.X + 15, Shop.Y + 19, 35, 8);
    internal Rectangle Upper => new(Shop.X + 22, Shop.Y + 10, 23, 8);
    internal Rectangle Inside => new(Hall.X, Hall.Y, 44, 22);
    internal Point[] Doors { get; } =
    [
        shop + new Point(69, 23), hall + new Point(20, 16),
        shop + new Point(69, 14), shop + new Point(69, 5)
    ];
    internal float Opacity = 1f;
}

public sealed class StarSeaPortProtoWorldSystem : ModSystem
{
    private const string Key = "PortSitesV1";
    internal static readonly List<PortSite> Sites = new();

    public override void ClearWorld() => Sites.Clear();
    public override void OnWorldUnload() => Sites.Clear();

    internal static bool Partner(Point source, out Point target)
    {
        foreach (PortSite site in Sites)
            for (int i = 0; i < site.Doors.Length; i++)
                if (source == site.Doors[i])
                {
                    target = site.Doors[i ^ 1];
                    return true;
                }
        target = default;
        return false;
    }

    internal static bool InHall(Player player)
    {
        Point tile = player.Center.ToTileCoordinates();
        foreach (PortSite site in Sites)
            if (site.Inside.Contains(tile))
                return true;
        return false;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (Sites.Count == 0)
            return;
        var points = new List<Point>();
        foreach (PortSite site in Sites)
        {
            points.Add(site.Shop);
            points.Add(site.Hall);
        }
        tag[Key] = points;
    }

    private static void Restore(Point shop, Point hall)
    {
        if (WorldGen.InWorld(shop.X, shop.Y - 9, 10) && WorldGen.InWorld(shop.X + 95, shop.Y + 30, 10)
            && WorldGen.InWorld(hall.X, hall.Y, 10) && WorldGen.InWorld(hall.X + 43, hall.Y + 21, 10))
            Sites.Add(new PortSite(shop, hall));
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Sites.Clear();
        var points = tag.GetList<Point>(Key);
        for (int i = 0; i + 1 < points.Count; i += 2)
            Restore(points[i], points[i + 1]);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Sites.Count);
        foreach (PortSite site in Sites)
        {
            writer.Write((short)site.Shop.X);
            writer.Write((short)site.Shop.Y);
            writer.Write((short)site.Hall.X);
            writer.Write((short)site.Hall.Y);
        }
    }

    public override void NetReceive(BinaryReader reader)
    {
        // WorldData is also broadcast for unrelated events. Don't flash a
        // closed facade over a local player who is already inside the shop.
        var opacity = new Dictionary<Point, float>();
        foreach (PortSite site in Sites)
            opacity[site.Shop] = site.Opacity;
        Sites.Clear();
        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            Restore(new Point(reader.ReadInt16(), reader.ReadInt16()), new Point(reader.ReadInt16(), reader.ReadInt16()));
        foreach (PortSite site in Sites)
            site.Opacity = opacity.GetValueOrDefault(site.Shop, 1f);
    }
}

public sealed class PortHallSpawn : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (StarSeaPortProtoWorldSystem.InHall(player))
            maxSpawns = 0;
    }
}
