using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using FracturedRefrain.Content.Walls.StarSeaPort;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.StarSeaPort.ShipyardCanvas;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class ShipyardUpgradeRegistry : ModSystem
{
    private const string SaveKey = "PortShipV1";
    internal sealed record Rule(string Id, string DisplayKey, Func<ShipyardCanvas, bool> Matches, string MissingKey);
    private static readonly Dictionary<string, Rule> Rules = new();
    private static readonly HashSet<int> SailTiles = new(), SailWalls = new();
    private static readonly HashSet<string> Upgrades = new();
    private static byte[] snapshot;
    internal static string ShipName { get; private set; } = "";
    internal static bool HasCertifiedShip => snapshot != null;
    internal static bool HasUpgrade(string id) => HasCertifiedShip && Upgrades.Contains(id);
    internal static ShipyardCanvas CertifiedCanvas => HasCertifiedShip ? Unpack(snapshot) : null;

    internal static void Register(Rule rule)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rule.Id);
        ArgumentNullException.ThrowIfNull(rule.Matches);
        Rules.Add(rule.Id, rule);
    }

    internal static void RegisterSailTile(int type) => SailTiles.Add(type);
    internal static void RegisterSailWall(int type) => SailWalls.Add(type);
    internal static bool IsSail(Cell c) => c.Wall != WallID.None && SailWalls.Contains(c.Wall) ||
        c.Active && SailTiles.Contains(c.Tile);

    public override void PostSetupContent()
    {
        RegisterSailWall(ModContent.WallType<PortSailWall>());
        Register(new("observation", "Mods.FracturedRefrain.StarSeaPort.Observation",
            c => c.HasFixture(ModContent.TileType<PortTelescopeTile>(), 2, 3, 2),
            "Mods.FracturedRefrain.StarSeaPort.NeedTelescope"));
    }

    public override void Unload()
    {
        Rules.Clear();
        SailTiles.Clear();
        SailWalls.Clear();
        ClearWorld();
    }

    public override void ClearWorld()
    {
        ShipName = "";
        snapshot = null;
        Upgrades.Clear();
    }

    public override void OnWorldUnload() => ClearWorld();

    internal static bool AtYard(Point p) => FirmamentPort.HasShipyard &&
        p.X is >= 1908 and <= 2051 && p.Y is >= 983 and <= 1060;

    internal static void Inspect(PortServices service)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !FirmamentPort.HasShipyard)
            return;
        ShipyardCanvas canvas = Capture();
        Inspection check = canvas.Inspect();
        service.Tell(check.Hull >= HullMinimum ? "HullReady" : "HullShort", check.Hull, HullMinimum - check.Hull);
        service.Tell(check.HelmClear ? "WheelReady" : check.Wheel ? "WheelBlocked" : "WheelMissing");
        service.Tell(check.Sail >= SailMinimum ? "SailReady" : "SailShort", check.Sail, SailMinimum - check.Sail);
        List<string> matches = new();
        foreach (Rule rule in Rules.Values)
        {
            if (rule.Matches(canvas))
            {
                matches.Add(rule.Id);
                service.Tell("UpgradeReady", NetworkText.FromKey(rule.DisplayKey));
            }
            else
                service.Tell("UpgradeMissing", NetworkText.FromKey(rule.DisplayKey), NetworkText.FromKey(rule.MissingKey));
        }
        if (!check.Passed)
        {
            service.Tell(HasCertifiedShip ? "ShipKept" : "NotCertified");
            return;
        }

        byte[] data = canvas.Pack();
        if (data.Length > MaxSnapshot)
        {
            service.Tell("ShipTooLarge");
            return;
        }
        snapshot = data;
        Upgrades.Clear();
        Upgrades.UnionWith(matches);
        service.Tell("Certified", ShipName.Length == 0 ? NetworkText.FromKey("Mods.FracturedRefrain.StarSeaPort.Unnamed") :
            NetworkText.FromLiteral(ShipName));
        PortTown.Broadcast();
    }

    internal static bool Rename(Player player, string name)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.ghost ||
            !AtYard(player.Center.ToTileCoordinates()) ||
            !HasCertifiedShip || name.Length is < 1 or > 24 ||
            !name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '·' or '\''))
            return false;
        ShipName = name;
        PortTown.Broadcast();
        return true;
    }

    // Reserve room for the rest of the world's systems inside a WorldData message.
    private const int MaxSnapshot = 32 * 1024;
    public override void SaveWorldData(TagCompound tag)
    {
        if (HasCertifiedShip)
            tag[SaveKey] = new TagCompound { ["Name"] = ShipName, ["Cells"] = snapshot, ["Upgrades"] = Upgrades.ToList() };
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        if (!tag.TryGet(SaveKey, out TagCompound ship) ||
            ship.GetByteArray("Cells") is not { Length: > 0 and <= MaxSnapshot } data)
            return;
        snapshot = data;
        ShipName = ship.GetString("Name");
        Upgrades.UnionWith(ship.GetList<string>("Upgrades"));
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((ushort)(snapshot?.Length ?? 0));
        if (!HasCertifiedShip)
            return;
        writer.Write(snapshot);
        writer.Write(ShipName);
        writer.Write((ushort)Upgrades.Count);
        foreach (string id in Upgrades)
            writer.Write(id);
    }

    public override void NetReceive(BinaryReader reader)
    {
        ClearWorld();
        int length = reader.ReadUInt16();
        if (length == 0)
            return;
        if (length > MaxSnapshot)
            throw new IOException("Invalid ship snapshot length");
        byte[] data = reader.ReadBytes(length);
        if (data.Length != length)
            throw new EndOfStreamException();
        ShipName = reader.ReadString();
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; i++)
            Upgrades.Add(reader.ReadString());
        snapshot = data;
    }
}
