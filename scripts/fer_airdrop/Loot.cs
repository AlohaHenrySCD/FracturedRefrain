// Run the production loot code against the local tML SDK. No game save or graphics device.
using System;
using System.Collections.Generic;
using System.Reflection;
using FracturedRefrain.Common.FerAirdrop;
using FracturedRefrain.Common.Hardmode.ClassAccessories;
using FracturedRefrain.Common.Hardmode.Foundry;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

static void Require(bool ok, string message)
{
    if (!ok)
        throw new InvalidOperationException(message);
}

Terraria.Program.SavePath = AppContext.BaseDirectory;
Main.dedServ = true;
Main.rand = new Terraria.Utilities.UnifiedRandom(7263);
Lang.InitializeLegacyLocalization();
Main.netMode = NetmodeID.MultiplayerClient;
Require(FerLoot.Roll(1).Length == 0, "A client cannot roll");
Main.netMode = NetmodeID.Server;
Require(FerLoot.Roll(3).Length == 0, "Invalid tier");

var items = new Dictionary<int, Item>();
ModItem[] accessories = [new HearthWatch(), new BrassScope(), new TideBottle(), new ForemanHorn()];
foreach (var modItem in accessories)
{
    var item = new Item { type = ItemID.Count + items.Count, maxStack = 1 };
    typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(modItem, item);
    ContentInstance.Register(modItem);
    modItem.SetDefaults();
    items.Add(item.type, item);
}

HashSet<int> supplies = [ItemID.LesserHealingPotion, ItemID.LesserManaPotion, ItemID.HealingPotion,
    ItemID.ManaPotion, ItemID.RecallPotion, ItemID.WormholePotion, ItemID.ShinePotion, ItemID.IronskinPotion,
    ItemID.SpelunkerPotion, ItemID.GravitationPotion, ItemID.GreaterHealingPotion, ItemID.GreaterManaPotion];
HashSet<int> gags = [ItemID.StinkPotion, ItemID.FishingSeaweed, ItemID.DirtBlock, ItemID.TinCan, ItemID.OldShoe, ItemID.PoopBlock];
HashSet<int> catches = [ItemID.FrogLeg, ItemID.Swordfish, ItemID.BalloonPufferfish, ItemID.ZephyrFish,
    ItemID.ReaverShark, ItemID.SawtoothShark, ItemID.Rockfish, ItemID.DemonConch, ItemID.ObsidianSwordfish,
    ItemID.CrystalSerpent, ItemID.Toxikarp, ItemID.Bladetongue, ItemID.ScalyTruffle];
int[][] gated =
[
    [.. items.Keys, ItemID.ObsidianSwordfish, ItemID.CrystalSerpent, ItemID.Toxikarp, ItemID.Bladetongue,
        ItemID.ScalyTruffle, ItemID.CobaltBar, ItemID.PalladiumBar, ItemID.MythrilBar, ItemID.OrichalcumBar,
        ItemID.AdamantiteBar, ItemID.TitaniumBar, ItemID.SoulofLight, ItemID.SoulofNight, ItemID.CrystalShard,
        ItemID.GreaterHealingPotion, ItemID.GreaterManaPotion, ItemID.BeamSword, ItemID.Amarok, ItemID.SkyFracture,
        ItemID.OnyxBlaster, ItemID.FrozenTurtleShell, ItemID.CrossNecklace, ItemID.StarCloak, ItemID.MagicQuiver,
        ItemID.PhilosophersStone, ItemID.ShadowFlameHexDoll],
    [ItemID.ChlorophyteBar, ItemID.TurtleShell, ItemID.LifeFruit, ItemID.MagicalHarp, ItemID.RainbowRod,
        ItemID.OpticStaff, ItemID.CharmofMyths],
    [ItemID.Ectoplasm, ItemID.SpectreBar, ItemID.TacticalShotgun, ItemID.SniperRifle, ItemID.PaladinsHammer,
        ItemID.ShadowbeamStaff, ItemID.MagnetSphere, ItemID.BlackBelt, ItemID.Tabi, ItemID.RifleScope, ItemID.PaladinsShield],
    [ItemID.XenoStaff, ItemID.LaserMachinegun, ItemID.Xenopopper, ItemID.CandyCornRifle, ItemID.RavenStaff,
        ItemID.NorthPole, ItemID.ChainGun],
    [ItemID.FragmentSolar, ItemID.FragmentVortex, ItemID.FragmentNebula, ItemID.FragmentStardust,
        ItemID.LunarOre, ItemID.LunarBar, ItemID.DayBreak, ItemID.SolarEruption, ItemID.VortexBeater,
        ItemID.Phantasm, ItemID.NebulaBlaze, ItemID.NebulaArcanum, ItemID.StardustDragonStaff, ItemID.StardustCellStaff]
];

void Check(int stage, bool events = true)
{
    NPC.downedMartians = NPC.downedHalloweenKing = NPC.downedChristmasIceQueen =
        NPC.downedChristmasSantank = NPC.downedGoblins = events;
    var seen = new HashSet<int>();
    for (byte tier = 0; tier < 3; tier++)
    {
        int[] counts = new int[5], classes = new int[4];
        int early = 0;
        long resale = 0;
        const int draws = 100000;
        int rolls = tier == 2 ? draws / 20 : draws;
        for (int i = 0; i < rolls; i++)
        {
            var rewards = FerLoot.Roll(tier);
            Require(rewards.Length == (tier == 2 ? 20 : 1), "Prize count");
            Require(tier != 2 || rewards[^1].Rare, "Platinum finale");
            foreach (var (type, stack, rare, fish) in rewards)
            {
                Require(type > 0 && stack > 0, "Empty prize");
                Require(catches.Contains(type) == fish && (!fish || rare), "Fishing flag");
                if (!items.TryGetValue(type, out var item))
                    items.Add(type, item = new Item(type));
                Require(item.type == type && item.maxStack >= stack, "Invalid item or stack");
                resale += Math.Max(1, item.value / 5) * stack;
                seen.Add(type);
                counts[fish ? 3 : rare ? 2 : supplies.Contains(type) ? 0 : gags.Contains(type) ? 4 : 1]++;
                if (type >= ItemID.Count)
                    classes[type - ItemID.Count]++;
                if (type is ItemID.FlinxStaff or ItemID.IceSkates or ItemID.ReaverShark or ItemID.SawtoothShark or ItemID.Rockfish)
                    early++;
            }
        }
        double[] odds = tier == 0 ? [.55, .30, .07, .03, .05] : [.25, .30, .25, .15, .05];
        for (int j = 0; j < counts.Length; j++)
        {
            double p = tier == 2 ? .95 * odds[j] + .05 * (j == 2 ? .625 : j == 3 ? .375 : 0) : odds[j];
            Require(Math.Abs(counts[j] / (double)draws - p) < .008, $"Tier {tier} error in category {j}");
        }
        if (stage == 1)
            foreach (int n in classes)
                Require(Math.Abs(n / (double)counts[2] - .10) < .02, "Class share");
        if (stage == 0 && !NPC.downedBoss1 && !NPC.downedBoss2)
        {
            Require(!seen.Contains(ItemID.DemonConch) && !seen.Contains(ItemID.WaterWalkingBoots), "Skipped two minor stages");
            Require(Math.Abs(early / (double)(counts[2] + counts[3]) - (tier == 0 ? 0 : .10)) < .012, "Early odds");
        }
        // Allow a 33.34% increase in the amount paid to the seller.
        double ratio = resale * (4.0 / 3) / rolls / (tier == 0 ? 5000 : tier == 1 ? 50000 : 1000000);
        Require(ratio < .5, $"Resale {ratio:P2} exceeds target at stage {stage}, tier {tier}");
        Console.WriteLine($"stage={stage} events={events} tier={tier} resale={ratio:P2} counts={string.Join('/', counts)}");
    }
    for (int i = 0; i < gated.Length; i++)
        foreach (int type in gated[i])
        {
            bool unlocked = stage > i && (events || i != 3 && type != ItemID.ShadowFlameHexDoll);
            Require(seen.Contains(type) == unlocked, $"Stage {stage}, ID {type}, expected unlocked={unlocked}");
        }
}

// Test out-of-order saves by clearing one mandatory flag at a time.
NPC.downedMechBoss1 = NPC.downedMechBoss2 = NPC.downedMechBoss3 = true;
NPC.downedPlantBoss = NPC.downedGolemBoss = NPC.downedMoonlord = true;
Main.hardMode = false;
Check(0);
NPC.downedBoss1 = true;
Check(0);
NPC.downedBoss2 = true;
Check(0);
Main.hardMode = true;
NPC.downedMechBoss2 = false;
Check(1);
NPC.downedMechBoss2 = true;
NPC.downedPlantBoss = false;
Check(2);
NPC.downedPlantBoss = true;
NPC.downedGolemBoss = false;
Check(3);
NPC.downedGolemBoss = true;
NPC.downedMoonlord = false;
Check(4);
NPC.downedMoonlord = true;
Check(4, false);
Check(4);
