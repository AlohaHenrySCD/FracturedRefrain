using System;
using System.Collections.Generic;
using System.Linq;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Buffs.ShamanGrove;
using FracturedRefrain.Content.Items.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

internal static class GroveWaterTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    internal static void Run(GroveResident[] residents, HarborPlayer a, HarborPlayer b)
    {
        var potion = ModContent.GetInstance<MiasmaPotion>();
        potion.SetDefaults();
        Check(potion.Item.consumable && potion.Item.useStyle == ItemUseStyleID.DrinkLiquid &&
            potion.Item.buffType == ModContent.BuffType<MiasmaWard>() && potion.Item.buffTime == 18000 &&
            potion.Item.value == Item.buyPrice(silver: 20), "Antidote dose and price");
        Player player = a.Player;
        HashSet<int> sales = new();
        foreach (GroveResident resident in residents)
        {
            a.Room = resident.Room;
            player.Bottom = resident.NPC.Bottom;
            resident.AddShops();
            string name = null;
            resident.OnChatButtonClicked(false, ref name);
            if (resident.Id is GroveResident.Chief or 6)
                Check(name == null, "Chief and courier remain story-only");
            else
            {
                Check(name != null, $"No shop for {resident.Id}");
                Check(NPCShopDatabase.TryGetNPCShop(NPCShopDatabase.GetShopName(resident.Type, name), out var shop),
                    $"Unregistered shop {name}");
                int[] items = shop.ActiveEntries.Select(entry => entry.Item.type).ToArray();
                int featured = resident.Id switch
                {
                    0 => potion.Type,
                    2 => ModContent.ItemType<GroveChair>(),
                    3 => ModContent.ItemType<GroveBanner>(),
                    4 => ModContent.ItemType<GroveMask>(),
                    5 => ModContent.ItemType<GroveHearth>(),
                    7 => ModContent.ItemType<GrovePlatform>(),
                    _ => -1
                };
                Check(items.Contains(featured) && items.All(sales.Add), $"Wrong or duplicate stock at {name}");
                player.Bottom += Vector2.UnitX * 240;
                name = null;
                resident.OnChatButtonClicked(false, ref name);
                Check(name == null, "No remote shopping");
            }
        }

        Check(sales.SetEquals(HarborFixtures.GroveTiles.Values.Concat(HarborFixtures.GroveWalls.Values)
            .Select(item => item.Type).Append(potion.Type)), "Grove shop assortment");
        a.Room = -1;
        var scene = new CursedWaterScene();
        foreach (var (left, right, _) in Grove.Pools)
        {
            player.Bottom = new Point((left + right) / 2, Grove.Water).ToWorldCoordinates(8, 1);
            Check(scene.IsSceneEffectActive(player) && Grove.TouchesCursedWater(player), "Wet feet");
        }
        foreach (var point in new[] { Grove.Fire, Grove.Pier, HarborMap.Arrival, new Point(5600, Grove.Water) })
        {
            player.Center = point.ToWorldCoordinates();
            Check(!scene.IsSceneEffectActive(player) && !Grove.TouchesCursedWater(player), "Other scenes");
        }

        Point site = new(6556, Grove.Water);
        Tile tile = Main.tile[site.X, site.Y];
        player.Bottom = site.ToWorldCoordinates(8, 2);
        bool Wet() => Grove.TouchesCursedWater(player);
        Rectangle Line() => GroveView.Waterline(site.X, site.Y);
        Check(Wet() && !Line().IsEmpty && !Grove.IsCursedWater(new(site.X, Grove.Surface(site.X))),
            "Natural pool outline");
        player.dead = true;
        Check(!Wet(), "Dead");
        player.dead = false;
        player.ghost = true;
        Check(!Wet(), "Ghost");
        player.ghost = false;
        a.Sailing = true;
        Check(!Wet() && !scene.IsSceneEffectActive(player), "Sailing");
        a.Sailing = false;
        a.Room = 14;
        Check(!Wet(), "Room");
        a.ReceiveVisit(-1, Grove.Region, 34);
        Check(!Wet(), "Arcade");
        a.ReceiveVisit(-1, Grove.Region, 2);
        // The normal player overlaps the two adjoining columns. Isolate one.
        int width = player.width;
        player.width = 8;
        player.Bottom = site.ToWorldCoordinates(8, 8);
        tile.LiquidAmount = 128;
        Check(!Wet() && Line().Y == site.Y * 16 + 8, "Exactly at the surface");
        player.Bottom += Vector2.UnitY;
        Check(Wet(), "Partial depth");
        tile.LiquidAmount = 0;
        Check(!Wet() && Line().IsEmpty, "Drained tile");
        tile.LiquidAmount = 255;
        tile.LiquidType = LiquidID.Honey;
        Check(!Wet() && Line().IsEmpty, "Foreign liquid");
        tile.LiquidType = LiquidID.Water;
        tile.HasTile = true;
        tile.TileType = TileID.Stone;
        Check(!Wet() && Line().IsEmpty, "Occluded water");
        tile.IsHalfBlock = true;
        Check(Wet() && !Line().IsEmpty, "Half block visible water");
        tile.LiquidAmount = 128;
        Check(!Wet() && Line().IsEmpty, "Half block hidden water");
        tile.IsHalfBlock = false;
        tile.LiquidAmount = 255;
        foreach (var slope in new[] { SlopeType.SlopeDownLeft, SlopeType.SlopeDownRight,
            SlopeType.SlopeUpLeft, SlopeType.SlopeUpRight })
        {
            tile.Slope = slope;
            player.Bottom = site.ToWorldCoordinates(8, 1);
            Check(Wet() == tile.TopSlope && Line().IsEmpty == tile.BottomSlope, "Sloped water");
        }
        tile.Slope = SlopeType.Solid;
        tile.ClearTile();
        player.width = width;
        player.Bottom = site.ToWorldCoordinates(8, 1);
        var state = player.GetModPlayer<GrovePlayer>();
        int erosion = ModContent.BuffType<GroveErosion>();
        void Tick(int ticks)
        {
            for (int i = 0; i < ticks; i++)
                state.PostUpdate();
        }
        Tick(29);
        Check(!player.HasBuff(erosion), "Short crossing");
        player.Bottom -= Vector2.UnitY;
        Tick(1);
        player.Bottom += Vector2.UnitY;
        Tick(29);
        Check(!player.HasBuff(erosion), "Consecutive contact");
        Tick(1);
        int index = player.FindBuffIndex(erosion);
        Check(index >= 0 && player.buffTime[index] == 120 && !b.Player.HasBuff(erosion), "Personal erosion");
        player.buffTime[index] = 100;
        Tick(1);
        Check(player.buffTime[index] == 120, "Refresh in water");
        player.Bottom -= Vector2.UnitY;
        player.buffTime[index]--;
        Tick(1);
        Check(player.buffTime[index] == 119, "No refresh on land");
        player.moveSpeed = 1;
        player.lifeRegen = 4;
        float regen = 1;
        state.PostUpdateEquips();
        state.UpdateBadLifeRegen();
        state.NaturalLifeRegen(ref regen);
        Check(player.moveSpeed == .88f && player.lifeRegen == -12 && regen == 0, "Erosion penalties");
        player.AddBuff(potion.Item.buffType, potion.Item.buffTime);
        int ward = player.FindBuffIndex(potion.Item.buffType);
        ModContent.GetInstance<MiasmaWard>().Update(player, ref ward);
        player.Bottom += Vector2.UnitY;
        Tick(60);
        Check(player.buffImmune[erosion] && !player.HasBuff(erosion), "Cure and prevent erosion");
        player.buffImmune[erosion] = false;
        player.ClearBuff(potion.Item.buffType);
        Tick(30);
        Check(player.HasBuff(erosion), "Ward expiry");
        player.ClearBuff(erosion);
        state.OnEnterWorld();
        Console.WriteLine("PASS  Ten cursed basins, liquid occlusion, immersion, erosion, ward, six shops, full inventory and distance checks");
    }

    internal static void Shores(GroveSpawn spawn, HarborPlayer a, HarborPlayer b)
    {
        Player first = a.Player, second = b.Player;
        void Stand(Player p, int x) => p.Bottom = new Point(x, Grove.Surface(x)).ToWorldCoordinates(8, 0);
        Stand(first, 6730);
        second.active = false;
        int range = 84, safe = 62, yRange = 46, ySafe = 34;
        spawn.EditSpawnRange(first, ref range, ref yRange, ref safe, ref ySafe);
        Check((range, safe, yRange, ySafe) == (96, 54, 46, 34), "Swamp spawn rectangle");
        foreach (int initial in new[] { 0, 5, 12 })
        {
            int rate = 600, cap = initial;
            spawn.EditSpawnRate(first, ref rate, ref cap);
            Check((rate, cap) == (initial == 0 ? (600, 0) : (82, initial == 5 ? 6 : 7)), "Spawn scaling");
        }
        first.calmed = true;
        int slow = 990, reduced = 3;
        spawn.EditSpawnRate(first, ref slow, ref reduced);
        Check(slow == 990 && reduced == 3, "Calming preserves vanilla rate and cap");
        first.calmed = false;
        // The SDK scans down to a solid tile (including platforms) and checks
        // the two columns x-1..x and three rows immediately above the landing.
        static bool Solid(int x, int y) => Main.tile[x, y].HasUnactuatedTile && Main.tileSolid[Main.tile[x, y].TileType];
        bool HasLanding(Player p, int x)
        {
            int top = (int)(p.position.Y / 16) - yRange;
            for (int y = top + 1; y < top + 2 * yRange; y++)
            {
                if (!Solid(x, y) || !GroveSpawn.ScreenClear(new(x, y), ySafe))
                    continue;
                bool clear = true;
                for (int i = x - 1; i <= x; i++)
                for (int j = y - 3; j < y; j++)
                    if (Solid(i, j) || Main.tile[i, j].LiquidType == LiquidID.Lava)
                        clear = false;
                if (!clear)
                    continue;
                var pool = new Dictionary<int, float>();
                spawn.EditSpawnPool(pool, new NPCSpawnInfo { Player = p, SpawnTileX = x, SpawnTileY = y,
                    Water = Main.tile[x, y - 1].LiquidAmount > 0 && Main.tile[x, y - 2].LiquidAmount > 0 });
                if (pool.Count == 2)
                    return true;
            }
            return false;
        }
        (int left, int right) Candidates(Player p)
        {
            int origin = (int)p.position.X / 16, left = 0, right = 0;
            for (int x = origin - range; x < origin + range; x++)
            {
                if (Math.Abs(x - origin) <= safe || !HasLanding(p, x))
                    continue;
                if (x < origin)
                    left++;
                else
                    right++;
            }
            return (left, right);
        }
        int minimum = int.MaxValue, columns = 0;
        for (int x = Grove.ShoreLeft; x < Grove.ShoreRight; x++)
        {
            if (Grove.Village(x))
                continue;
            Stand(first, x);
            var (left, right) = Candidates(first);
            minimum = Math.Min(minimum, left + right);
            columns++;
        }
        Check(columns == 879 && minimum > 0, "Every forest column has at least one natural approach");
        Stand(first, 6730);
        var solo = Candidates(first);
        second.active = true;
        Stand(second, 7470);
        var east = Candidates(second);
        Check(solo.left > 0 && solo.right > 0 && Candidates(first) == solo && east.left > 0 && east.right > 0 &&
            !GroveSpawn.TryRelief(first, ySafe), "Solo and opposite shores retain natural candidates");
        Stand(second, 6824);
        var sameA = Candidates(first);
        var sameB = Candidates(second);
        Check(sameA.left > 0 && sameA.right == 0 && sameB.left == 0 && sameB.right > 0 &&
            !GroveSpawn.TryRelief(first, ySafe) && !GroveSpawn.TryRelief(second, ySafe), "Same-shore natural spawns");
        Stand(first, 6557);
        Stand(second, 6651);
        Check(Candidates(first) == (0, 0) && Candidates(second).right > 0, "Covered outer player, open inner player");
        Main.netMode = NetmodeID.MultiplayerClient;
        Check(!GroveSpawn.TryRelief(first, ySafe), "No client spawns");
        Main.netMode = NetmodeID.Server;
        second.calmed = true;
        Check(!GroveSpawn.TryRelief(first, ySafe), "Repellent suppresses relief");
        second.calmed = false;
        var originals = Main.npc.Skip(20).Take(7).ToArray();
        for (int i = 20; i < 27; i++)
        {
            var npc = Main.npc[i] = new NPC { active = true, whoAmI = i };
            npc.ai[3] = -1;
            typeof(NPC).GetProperty("ModNPC").SetValue(npc, Main.npc[8].ModNPC);
        }
        int fullRate = 600, fullCap = 9;
        spawn.EditSpawnRate(first, ref fullRate, ref fullCap);
        Check(fullCap == 0 && !GroveSpawn.TryRelief(first, ySafe), "Shared shore cap");
        originals.CopyTo(Main.npc, 20);
        var before = Main.npc.Where(n => n.active).ToHashSet();
        spawn.EditSpawnRange(first, ref range, ref yRange, ref safe, ref ySafe);
        Stand(first, 6651);
        Stand(second, 6557);
        Check(Candidates(second) == (0, 0) && !GroveSpawn.TryRelief(second, ySafe), "Same-shore shared cooldown");
        NPC created = Main.npc.Single(n => n.active && !before.Contains(n));
        Check(created.netUpdate && Grove.Swamp(created.Center.ToTileCoordinates()) == -1 &&
            Math.Abs(created.Center.X - first.Center.X) >= 40 * 16 &&
            Math.Abs(created.Center.X - second.Center.X) >= 40 * 16, "Safe fallback");
        created.active = false;
        Main.netMode = NetmodeID.SinglePlayer;
        Console.WriteLine($"PASS  Natural columns left/right, minimum {minimum} across {columns} positions, solo west {solo}, split west {solo} east {east}, " +
            $"same shore {sameA} / {sameB}, covered edge (0, 0) with one server spawn");
    }
}
