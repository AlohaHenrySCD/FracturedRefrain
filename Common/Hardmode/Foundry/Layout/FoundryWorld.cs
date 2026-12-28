using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed partial class FoundryWorld : ModSystem
{
    internal static Rectangle Bounds { get; private set; }
    internal static Point Node(StationKind kind) => Bounds.IsEmpty ? default : new FoundryPlan(Bounds).Node(kind);

    private bool equipped;
    private const string Key = "SeventhFoundryBounds";
    private const string Text = "FoundryLayout.";
    private const int Margin = 2;
    private static readonly Point[] sizes = [new(240, 105), new(156, 81), new(54, 33)];
    private static readonly (Player Owner, Rectangle Site, ulong Until)[] previews =
        new (Player, Rectangle, ulong)[Main.maxPlayers];

    public override void ClearWorld()
    {
        requestedGate = null;
        refresh = 0;
        equipped = false;
        Bounds = Rectangle.Empty;
        Array.Clear(previews);
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!Bounds.IsEmpty) tag[Key] = Bounds;
        if (equipped) tag["FoundryEquipped"] = true;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Restore(tag.Get<Rectangle>(Key));
        equipped = tag.GetBool("FoundryEquipped");
    }

    public override void PostWorldLoad()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || equipped || Bounds.IsEmpty ||
            !ShatteredFirmamentSystem.InMainWorld) return;
        new FoundryPlan(Bounds).Equip(true);
        equipped = true;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((short)Bounds.X);
        writer.Write((short)Bounds.Y);
        writer.Write((short)Bounds.Width);
        writer.Write((short)Bounds.Height);
    }

    public override void NetReceive(BinaryReader reader) =>
        Restore(new Rectangle(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()));

    private static void Restore(Rectangle r) =>
        Bounds = Array.IndexOf(sizes, new Point(r.Width, r.Height)) >= 0 && FitsWorld(r) ? r : Rectangle.Empty;

    private static bool FitsWorld(Rectangle r) => r.Top >= Main.UnderworldLayer + Margin &&
        r.X >= 16 && r.X <= Main.maxTilesX - r.Width - 16 && r.Y <= Main.maxTilesY - r.Height - 48;

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        int cleanup = tasks.FindIndex(pass => pass.Name == "Tile Cleanup");
        if (cleanup < 0) return;
        tasks.Insert(cleanup + 1, new PassLegacy("Seventh Foundry", (progress, _) =>
        {
            if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld || !Bounds.IsEmpty)
                return;
            progress.Message = Language.GetTextValue(Expedition.Prefix + Text + "Generating");
            // Search towards both ash forests, away from the central spawn of inverted worlds.
            int side = WorldGen.genRand.NextBool() ? 1 : -1;
            foreach (Point size in sizes)
            {
                int deck = FoundryPlan.Deck(size.X);
                for (int distance = Main.maxTilesX / 4; distance < Main.maxTilesX / 2 - size.X / 2 - 96; distance += 2)
                for (int sign = -1; sign <= 1; sign += 2)
                for (int height = 138; height >= 90; height -= 2)
                {
                    var site = new Rectangle(Main.maxTilesX / 2 + distance * sign * side - size.X / 2,
                        Main.maxTilesY - height - deck, size.X, size.Y);
                    if (!FitsWorld(site) || !OpenGate(site.Left - 1, site.Y + deck) ||
                        !OpenGate(site.Right, site.Y + deck) || !ClearSite(site, true) ||
                        !GenVars.structures.CanPlace(site, Margin))
                        continue;
                    Construct(site);
                    GenVars.structures.AddProtectedStructure(site, Margin);
                    return;
                }
            }
            Mod.Logger.Warn("No site for the Seventh Foundry. Use the survey plan in the Underworld.");
        }));
    }

    private static bool OpenGate(int x, int deck)
    {
        for (int y = deck - 1; y >= deck - 7; y--)
        {
            Tile t = Main.tile[x, y];
            if (t.LiquidAmount != 0 || t.HasTile && Main.tileSolid[t.TileType]) return false;
        }
        return true;
    }

    private static bool Wiring(Tile t) =>
        t.RedWire || t.BlueWire || t.GreenWire || t.YellowWire || t.HasActuator || t.IsActuated;

    private static bool Blocked(Tile t) =>
        t.HasTile || t.WallType != WallID.None || t.LiquidAmount != 0 || Wiring(t);

    private static bool CanClear(NPC npc) => !npc.friendly && !npc.townNPC && !npc.boss &&
        !NPCID.Sets.ShouldBeCountedAsBoss[npc.type] && !npc.dontTakeDamage && (npc.damage > 0 || npc.CanBeChasedBy());

    private static bool ClearSite(Rectangle site, bool generating)
    {
        Rectangle buffer = site;
        buffer.Inflate(Margin, Margin);
        int deck = site.Top + FoundryPlan.Deck(site.Width);
        for (int i = buffer.Left; i < buffer.Right; ++i)
        for (int j = buffer.Top; j < buffer.Bottom; ++j)
        {
            Tile t = Main.tile[i, j];
            if (!generating)
            {
                if (Blocked(t)) return false;
                continue;
            }
            if (Wiring(t)) return false;
            // The cellar is sealed on three sides. Nothing wet may adjoin the open gates or roof.
            bool inside = site.Contains(i, j);
            if (t.LiquidAmount != 0 && (t.LiquidType != LiquidID.Lava || !inside && j <= deck))
                return false;
            if (t.WallType is not (WallID.None or WallID.ObsidianBackUnsafe)) return false;
            if (!t.HasTile) continue;
            if (!inside && j < deck && j >= deck - 7 && Main.tileSolid[t.TileType]) return false;
            if (t.TileType is TileID.Ash or TileID.AshGrass or TileID.Hellstone or TileID.Obsidian) continue;
            if (t.TileType is TileID.AshPlants or TileID.AshVines or TileID.ImmatureHerbs
                or TileID.MatureHerbs or TileID.BloomingHerbs) continue;
            // Leave multitile objects straddling the edges intact.
            if (!inside || t.TileType is not (TileID.TreeAsh
                or TileID.Stalactite or TileID.Pots or TileID.SmallPiles or TileID.LargePiles
                or TileID.LargePiles2 or TileID.LavaDrip))
                return false;
        }
        foreach (Chest chest in Main.chest)
            if (chest != null && buffer.Intersects(new Rectangle(chest.x, chest.y, 2, 2))) return false;
        foreach (Sign sign in Main.sign)
            if (sign != null && buffer.Intersects(new Rectangle(sign.x, sign.y, 2, 2))) return false;
        foreach (Point16 point in TileEntity.ByPosition.Keys)
            if (buffer.Contains(point.X, point.Y)) return false;
        if (generating) return true;
        Rectangle pixels = new(buffer.X * 16, buffer.Y * 16, buffer.Width * 16, buffer.Height * 16);
        foreach (Player p in Main.ActivePlayers)
            if (pixels.Intersects(p.Hitbox)) return false;
        foreach (NPC npc in Main.ActiveNPCs)
            if (pixels.Intersects(npc.Hitbox) && !CanClear(npc)) return false;
        return true;
    }

    private static Rectangle Survey(int x, int y, out bool clear)
    {
        Rectangle fallback = default;
        foreach (Point size in sizes)
        {
            Rectangle site = new(x, y + 1 - FoundryPlan.Deck(size.X), size.X, size.Y);
            if (!FitsWorld(site)) continue;
            fallback = site;
            if (!ClearSite(site, false)) continue;
            clear = true;
            return site;
        }
        clear = false;
        return fallback;
    }

    internal static void Deploy(Player player, byte data, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            data > 1 || !player.active || player.dead || player.ghost || player.noItems || player.CCed ||
            player.HeldItem.ModItem is not FoundryBlueprint || !Main.hardMode)
            return;
        if (!Bounds.IsEmpty)
        {
            int delta = Bounds.Left - player.Center.ToTileCoordinates().X;
            Expedition.Tell(player, Text + (delta < 0 ? "West" : delta > 0 ? "East" : "Here"), Math.Abs(delta));
            return;
        }
        var preview = previews[player.whoAmI];
        if (y < Main.UnderworldLayer || !Expedition.InReach(player, x, y))
        {
            if (data == 0) previews[player.whoAmI] = default;
            Expedition.Tell(player, Text + "Reach");
            return;
        }
        Rectangle plan = preview.Site;
        bool sameSite = preview.Owner == player && Main.GameUpdateCount < preview.Until && plan.X == x &&
            plan.Y + FoundryPlan.Deck(plan.Width) == y + 1 && FitsWorld(plan);
        if (data == 0)
        {
            if (!sameSite)
            {
                previews[player.whoAmI] = default;
                plan = Survey(x, y, out bool clear);
                if (!clear)
                {
                    Expedition.Tell(player, Text + "Obstructed");
                    return;
                }
            }
            previews[player.whoAmI] = (player, plan, Main.GameUpdateCount + 900);
            if (Main.netMode == NetmodeID.Server)
            {
                byte index = (byte)Array.IndexOf(sizes, new Point(plan.Width, plan.Height));
                ModPacket notice = FoundryDelivery.Notice(index);
                notice.Write((short)x);
                notice.Write((short)y);
                notice.Send(player.whoAmI);
            }
            else ModContent.GetInstance<FoundryWorld>().refresh = 0;
            Expedition.Tell(player, Text + "Preview", plan.Width, plan.Height);
            return;
        }
        if (!sameSite)
        {
            Expedition.Tell(player, Text + "Expired");
            return;
        }
        if (!ClearSite(plan, false))
        {
            Expedition.Tell(player, Text + "Obstructed");
            return;
        }
        // Only the confirmed build clears ordinary enemies. Never run their loot hooks.
        Rectangle area = new(plan.X * 16, plan.Y * 16, plan.Width * 16, plan.Height * 16);
        foreach (NPC npc in Main.ActiveNPCs)
            if (area.Intersects(npc.Hitbox) && CanClear(npc))
                Engineer.ChiefEngineer.Despawn(npc);
        Construct(plan);
        Expedition.Tell(player, Text + "Built");
    }

    private static void Construct(Rectangle site)
    {
        new FoundryPlan(site).Build();
        Bounds = site;
        ModContent.GetInstance<FoundryWorld>().equipped = true;
        Array.Clear(previews);
        ModContent.GetInstance<FoundryWorld>().Mod.Logger.Info($"Seventh Foundry at {site}");
        if (Main.netMode != NetmodeID.Server || WorldGen.gen) return;
        const int chunk = 40;
        for (int x = site.Left; x < site.Right; x += chunk)
        for (int y = site.Top; y < site.Bottom; y += chunk)
            NetMessage.SendTileSquare(-1, x, y, Math.Min(chunk, site.Right - x), Math.Min(chunk, site.Bottom - y));
        NetMessage.SendData(MessageID.WorldData);
    }
}
