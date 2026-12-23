using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Harbor;

internal enum ShipSlot : byte { Bow, Hull, Rigging, Navigation }
internal enum ShipAnchor : byte { Prow, Keel, Mast, Helm }

internal sealed record ShipMod(string Key, int ItemType, ShipSlot Slot, string EffectKey,
    ShipAnchor? Anchor, string GrantsRoute, Action<Vector2, float> Draw);

internal static class ShipModRegistry
{
    internal const int MaxKeyBytes = 128;
    private static bool Fits(string key) => Encoding.UTF8.GetByteCount(key) <= MaxKeyBytes;

    internal static readonly ShipSlot[] Slots = Enum.GetValues<ShipSlot>();
    private static readonly Dictionary<string, ShipMod> ByKey = new(StringComparer.Ordinal);
    private static readonly Dictionary<int, ShipMod> ByType = new();
    private static readonly string[] Installed = new string[Slots.Length];

    internal static void Register(ModItem item, ShipSlot slot, string effectKey, ShipAnchor? anchor = null,
        string grantsRoute = null, Action<Vector2, float> draw = null, string key = null) =>
        Register(new(key ?? item.FullName, item.Type, slot, effectKey, anchor, grantsRoute, draw));

    internal static void Register(ShipMod part)
    {
        if (string.IsNullOrWhiteSpace(part.Key) || !Fits(part.Key) || part.ItemType <= 0 ||
            !Enum.IsDefined(part.Slot) || Shipyard.Materials.Any(m => m.Type == part.ItemType) ||
            ByKey.ContainsKey(part.Key) || ByType.ContainsKey(part.ItemType))
            throw new ArgumentException("Invalid or duplicate ship modification", nameof(part));
        ByKey.Add(part.Key, part);
        ByType.Add(part.ItemType, part);
    }

    internal static void Unload()
    {
        ByType.Clear();
        ByKey.Clear();
        Clear();
    }

    internal static void Clear() => Array.Clear(Installed);
    internal static string Key(ShipSlot slot) => Installed[(int)slot] ?? "";
    internal static ShipMod Match(ShipSlot slot, int type) =>
        ByType.TryGetValue(type, out var part) && part.Slot == slot ? part : null;
    internal static ShipMod Active(ShipSlot slot) =>
        ByKey.TryGetValue(Key(slot), out var part) && part.Slot == slot ? part : null;
    internal static int Count => Slots.Count(slot => Active(slot) != null);
    internal static bool Grants(string route) => !string.IsNullOrEmpty(route) &&
        Array.Exists(Slots, slot => Active(slot)?.GrantsRoute == route);
    internal static void Set(ShipSlot slot, string key) => Installed[(int)slot] = key;

    internal static void Save(TagCompound tag)
    {
        TagCompound mods = new();
        foreach (var slot in Slots)
            if (Key(slot).Length > 0)
                mods[slot.ToString()] = Key(slot);
        if (mods.Count > 0)
            tag["ShipMods"] = mods;
    }

    internal static void Load(TagCompound tag)
    {
        TagCompound mods = tag.GetCompound("ShipMods");
        foreach (var slot in Slots)
            Set(slot, mods.GetString(slot.ToString()));
    }

    internal static void Write(BinaryWriter writer)
    {
        foreach (var slot in Slots)
        {
            string key = Key(slot);
            writer.Write(Fits(key) ? key : "");
        }
    }

    internal static void Read(BinaryReader reader)
    {
        foreach (var slot in Slots)
        {
            string key = reader.ReadString();
            Set(slot, Fits(key) ? key : "");
        }
    }
}
