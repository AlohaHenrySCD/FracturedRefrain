using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Content.NPCs.Town.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class PortResidentRegistry : ModSystem
{
    private const string Key = "PortResidentPermitsV1";
    private static readonly Rectangle RegistryOffice = new(1512, Street - 12, 34, 12);
    internal sealed record Resident(int NpcType, string Id, string DisplayKey, Func<bool> Unlocked,
        Rectangle? PreferredArea = null);
    private static readonly Dictionary<int, Resident> Residents = new();
    private static readonly Dictionary<string, Point> Offices = new();
    private static readonly HashSet<string> Permits = new();

    public override void PostSetupContent()
    {
        Office<PortBakerNPC>(1328, Street);
        Office<PortMasonNPC>(1374, Street);
        Office<PortDoorRegistrarNPC>(1575, Street);
        Office<PortNavigatorNPC>(1567, Street - 12);
        Office<PortMasterNPC>(1646, Street);
        Office<PortShipwrightNPC>(1945, Street);
        Office<PortResidentManagerNPC>(1529, Street);
    }

    private static void Office<T>(int x, int floor) where T : PortResident
    {
        string id = typeof(T).Name;
        Register(new(ModContent.NPCType<T>(), id, $"Mods.FracturedRefrain.StarSeaPort.NPCs.{id}.DisplayName", () => true));
        Offices.Add(id, new Point(x, floor));
    }

    // Register future arrivals in PostSetupContent. Only the seven offices bypass permits.
    internal static void Register(Resident resident)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resident.Id);
        ArgumentNullException.ThrowIfNull(resident.Unlocked);
        if (ModContent.GetModNPC(resident.NpcType) is not PortResident || Residents.Values.Any(r => r.Id == resident.Id))
            throw new ArgumentException($"Invalid or duplicate port resident: {resident.Id}");
        Residents.Add(resident.NpcType, resident);
    }

    internal static bool IsApproved(string id) => Offices.ContainsKey(id) || Permits.Contains(id);
    internal static bool CanSpawn(int type) => Active && Residents.TryGetValue(type, out var r) && IsApproved(r.Id);

    public override void Unload()
    {
        Residents.Clear();
        Offices.Clear();
        ClearWorld();
    }

    public override void ClearWorld() => Permits.Clear();
    public override void OnWorldUnload() => ClearWorld();

    public override void SaveWorldData(TagCompound tag)
    {
        if (Permits.Count > 0)
            tag[Key] = Permits.ToList();
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Permits.Clear();
        Permits.UnionWith(tag.GetList<string>(Key));
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((ushort)Permits.Count);
        foreach (string id in Permits)
            writer.Write(id);
    }

    public override void NetReceive(BinaryReader reader)
    {
        int count = reader.ReadUInt16();
        Permits.Clear();
        for (int i = 0; i < count; i++)
            Permits.Add(reader.ReadString());
    }

    private static Point? Score(int x, int y, int type, int ignore = -1)
    {
        if (!WorldGen.StartRoomCheck(x, y) || !WorldGen.RoomNeeds(type) ||
            WorldGen.houseTile[TileID.StinkbugHousingBlocker] || WorldGen.houseTile[TileID.StinkbugHousingBlockerEcho] ||
            !WorldGen.CheckSpecialTownNPCSpawningConditions(type))
            return null;
        WorldGen.ScoreRoom(ignore, type);
        return WorldGen.hiScore > 0 ? new Point(WorldGen.bestX, WorldGen.bestY) : null;
    }

    // Every legal room contains a chair-equivalent. Probe each furnished room
    // once, deduplicating the whole flood fill, not just one chair or one floor.
    private static List<Point> Vacancies(int type, Rectangle? preferred = null)
    {
        var homes = new List<Point>();
        var visited = new HashSet<Point>();
        var seats = TileID.Sets.RoomNeeds.CountsAsChair;
        void Scan(Rectangle area)
        {
            for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasUnactuatedTile || !seats.Contains(t.TileType))
                    continue;
                int radius = Main.tileSolid[t.TileType] ? 1 : 0;
                for (int i = x - radius; i <= x + radius; i++)
                for (int j = y - radius; j <= y + radius; j++)
                {
                    if (!visited.Add(new Point(i, j)))
                        continue;
                    Point? home = Score(i, j, type);
                    for (int n = 0; n < WorldGen.numRoomTiles; n++)
                        visited.Add(new Point(WorldGen.roomX[n], WorldGen.roomY[n]));
                    if (home is Point p && area.Contains(p))
                        homes.Add(p);
                }
            }
        }
        Scan(TownBounds);
        foreach (PortSite site in Sites)
            if (PortPassage.Usable(site.Doors[0]) && PortPassage.Usable(site.Doors[1]))
                Scan(site.Inside);
        if (preferred is Rectangle region)
            homes = homes.OrderByDescending(p => region.Contains(p)).ToList();
        return homes;
    }

    private static bool Reachable(Point p)
    {
        foreach (PortSite site in Sites)
            if (site.Inside.Contains(p))
                return PortPassage.Usable(site.Doors[0]) && PortPassage.Usable(site.Doors[1]);
        return true;
    }

    internal static int Settle(bool recall = false)
    {
        if (!Active || Main.netMode == NetmodeID.MultiplayerClient)
            return 0;
        int returned = 0;
        foreach (Resident resident in Residents.Values)
        {
            if (!IsApproved(resident.Id))
                continue;
            int type = resident.NpcType;
            int index = NPC.FindFirstNPC(type);
            NPC npc = index < 0 ? null : Main.npc[index];
            if (npc is { homeless: false } && !recall)
                continue;
            Point? home = null;
            if (Offices.TryGetValue(resident.Id, out Point office))
            {
                home = Score(office.X, office.Y - 5, type, index);
                if (home?.Y != office.Y)
                    home = null;
            }
            else
            {
                if (npc is { homeless: false } && WorldGen.InWorld(npc.homeTileX, npc.homeTileY, 10) &&
                    Reachable(new Point(npc.homeTileX, npc.homeTileY)))
                    home = Score(npc.homeTileX, npc.homeTileY - 1, type, index);
                if (home == null && Vacancies(type, resident.PreferredArea) is [var first, ..])
                    home = first;
            }
            if (House(type, index, home, recall, out bool moved) && moved)
                returned++;
        }
        return returned;
    }

    private static bool House(int type, int index, Point? home, bool recall, out bool moved)
    {
        moved = false;
        if (!CanSpawn(type) || Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        Point target = home ?? new Point(Plaza, Street);
        Vector2 feet = target.ToWorldCoordinates(8, 0);
        bool spawned = index < 0;
        if (spawned)
        {
            index = NPC.NewNPC(Entity.GetSource_TownSpawn(), (int)feet.X, (int)feet.Y, type);
            if ((uint)index >= Main.maxNPCs)
                return false;
            Main.townNPCCanSpawn[type] = false;
        }
        NPC npc = Main.npc[index];
        bool move = recall && !spawned && Vector2.DistanceSquared(npc.Bottom, feet) > 48 * 48;
        if (move)
        {
            npc.Bottom = feet;
            npc.velocity = Vector2.Zero;
        }
        if (Main.netMode == NetmodeID.Server && (spawned || move))
            NetMessage.SendData(MessageID.SyncNPC, number: index);
        npc.UpdateHomeTileState(home == null, target.X, target.Y);
        npc.netUpdate = true;
        moved = spawned || move;
        return true;
    }

    internal static void Review(PortServices service)
    {
        if (!Active || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Resident pending = Residents.Values.FirstOrDefault(r => !IsApproved(r.Id) && r.Unlocked());
        if (pending != null && !RegistryOffice.Contains(service.Player.Center.ToTileCoordinates()))
        {
            Settle(recall: true);
            service.Tell("VisitOffice", NetworkText.FromKey(pending.DisplayKey));
            return;
        }
        int returned = Settle(recall: pending == null);
        if (pending != null)
        {
            NetworkText name = NetworkText.FromKey(pending.DisplayKey);
            var homes = Vacancies(pending.NpcType, pending.PreferredArea);
            if (homes.Count == 0)
            {
                service.Tell("NeedRoom", name);
                return;
            }
            Permits.Add(pending.Id);
            if (!House(pending.NpcType, NPC.FindFirstNPC(pending.NpcType), homes[0], true, out _))
            {
                Permits.Remove(pending.Id);
                service.Tell("NoSlot", name);
                return;
            }
            PortTown.Broadcast();
            service.Tell("Welcome", name, homes[0].X, homes[0].Y);
            return;
        }

        var names = Residents.Values.Where(r => IsApproved(r.Id) && NPC.AnyNPCs(r.NpcType))
            .Select(r => NetworkText.FromKey(r.DisplayKey)).ToArray();
        var roster = NetworkText.FromFormattable(string.Join(" · ", Enumerable.Range(0, names.Length).Select(i => $"{{{i}}}")), names);
        service.Tell("Roster", names.Length, roster);
        service.Tell("Vacant", Vacancies(NPCID.Guide).Count, returned);
    }
}
