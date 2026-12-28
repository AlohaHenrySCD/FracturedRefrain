using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode.ClassAccessories;
using FracturedRefrain.Common.Hardmode.Foundry;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.FerAirdrop;

internal static class FerLoot
{
    internal static (int Type, int Stack, bool Rare, bool Fish)[] Roll(byte tier)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || tier > 2)
            return [];

        // Snapshot the eligible prizes once, including all twenty draws in a platinum box.
        var pool = new Pool(tier == 0);
        var rewards = new (int Type, int Stack, bool Rare, bool Fish)[tier == 2 ? 20 : 1];
        for (int i = 0; i < rewards.Length; i++)
            rewards[i] = pool.Draw(i == 19);
        return rewards;
    }

    private sealed class Pool
    {
        private readonly bool silver;
        private readonly List<(int Type, int Stack)> supplies;
        private readonly List<(int Type, int Stack)> materials;
        private readonly List<int> gear =
        [
            ItemID.HermesBoots, ItemID.CloudinaBottle, ItemID.MagicMirror,
            ItemID.AncientChisel, ItemID.Radar, ItemID.IceBlade, ItemID.BonePickaxe
        ];
        private readonly List<int> fish = [ItemID.Swordfish, ItemID.FrogLeg];
        private readonly List<int> earlyGear = [];
        private readonly List<int> earlyFish = [];
        private readonly int[] classItems = [];
        private static readonly (int Type, int Stack)[] Gags =
        [
            (ItemID.PoopBlock, 10), (ItemID.DirtBlock, 999), (ItemID.OldShoe, 1),
            (ItemID.TinCan, 1), (ItemID.StinkPotion, 3), (ItemID.FishingSeaweed, 1)
        ];

        internal Pool(bool silver)
        {
            this.silver = silver;
            int n = silver ? 1 : 4;
            supplies =
            [
                (silver ? ItemID.LesserHealingPotion : ItemID.HealingPotion, 5 * n),
                (silver ? ItemID.LesserManaPotion : ItemID.ManaPotion, 5 * n),
                (ItemID.RecallPotion, n), (ItemID.WormholePotion, n), (ItemID.ShinePotion, n),
                (ItemID.IronskinPotion, n), (ItemID.SpelunkerPotion, n), (ItemID.GravitationPotion, n)
            ];
            materials =
            [
                (ItemID.IronBar, 2 * n), (ItemID.GoldBar, n), (ItemID.Feather, 3 * n),
                (ItemID.FallenStar, n), (ItemID.SharkFin, n), (ItemID.JungleSpores, 2 * n)
            ];
            if (!silver)
            {
                materials.AddRange([(ItemID.Ruby, 3), (ItemID.Diamond, 2),
                    (ItemID.LifeCrystal, 1), (ItemID.HeartLantern, 1)]);
                gear.AddRange([ItemID.LifeformAnalyzer, ItemID.MetalDetector, ItemID.ShinyRedBalloon,
                    ItemID.FeralClaws, ItemID.BlizzardinaBottle, ItemID.Compass, ItemID.DepthMeter,
                    ItemID.BandofRegeneration, ItemID.ClimbingClaws, ItemID.ShoeSpikes, ItemID.JellyfishNecklace]);
                fish.AddRange([ItemID.BalloonPufferfish, ItemID.ZephyrFish]);
            }

            // Only specifically listed pre-Hardmode conveniences can appear one step early.
            bool late = NPC.downedBoss2 || NPC.downedBoss3 || Main.hardMode;
            if (late || NPC.downedBoss1)
            {
                gear.AddRange([ItemID.FlinxStaff, ItemID.IceSkates]);
                fish.AddRange([ItemID.ReaverShark, ItemID.SawtoothShark, ItemID.Rockfish]);
                if (!silver)
                    gear.AddRange([ItemID.SandstorminaBottle, ItemID.EnchantedSword]);
            }
            else if (!silver)
            {
                earlyGear.AddRange([ItemID.FlinxStaff, ItemID.IceSkates]);
                earlyFish.AddRange([ItemID.ReaverShark, ItemID.SawtoothShark, ItemID.Rockfish]);
            }

            if (late)
            {
                fish.Add(ItemID.DemonConch);
                if (!silver)
                    gear.AddRange([ItemID.WaterWalkingBoots, ItemID.LavaCharm, ItemID.ObsidianRose]);
            }
            else if (NPC.downedBoss1 && !silver)
            {
                earlyGear.Add(ItemID.WaterWalkingBoots);
                earlyFish.Add(ItemID.DemonConch);
            }

            // Progression is cumulative. A stray late boss flag cannot skip a missing gate.
            if (!Main.hardMode)
                return;
            int[] firstTier = [ModContent.ItemType<HearthWatch>(), ModContent.ItemType<BrassScope>(),
                ModContent.ItemType<TideBottle>(), ModContent.ItemType<ForemanHorn>()];
            bool mechs = NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3;
            if (!mechs)
                classItems = firstTier;
            else
                gear.AddRange(firstTier);
            fish.Add(ItemID.ObsidianSwordfish);
            if (silver)
                return;

            supplies.AddRange([(ItemID.GreaterHealingPotion, 5), (ItemID.GreaterManaPotion, 10)]);
            materials.AddRange([(ItemID.CobaltBar, 3), (ItemID.PalladiumBar, 3),
                (ItemID.MythrilBar, 2), (ItemID.OrichalcumBar, 2), (ItemID.AdamantiteBar, 1),
                (ItemID.TitaniumBar, 1), (ItemID.SoulofLight, 5), (ItemID.SoulofNight, 5),
                (ItemID.CrystalShard, 4)]);
            gear.AddRange([ItemID.BeamSword, ItemID.Amarok, ItemID.SkyFracture, ItemID.OnyxBlaster,
                ItemID.FrozenTurtleShell, ItemID.MagmaStone, ItemID.CrossNecklace, ItemID.StarCloak,
                ItemID.MagicQuiver, ItemID.PhilosophersStone]);
            if (NPC.downedGoblins)
                gear.Add(ItemID.ShadowFlameHexDoll);
            fish.AddRange([ItemID.CrystalSerpent, ItemID.Bladetongue, ItemID.Toxikarp, ItemID.ScalyTruffle]);

            if (!mechs)
                return;
            materials.AddRange([(ItemID.ChlorophyteBar, 1), (ItemID.TurtleShell, 1), (ItemID.LifeFruit, 1)]);
            gear.AddRange([ItemID.MagicalHarp, ItemID.RainbowRod, ItemID.OpticStaff, ItemID.CharmofMyths]);

            if (!NPC.downedPlantBoss)
                return;
            materials.AddRange([(ItemID.Ectoplasm, 2), (ItemID.SpectreBar, 1)]);
            gear.AddRange([ItemID.TacticalShotgun, ItemID.SniperRifle, ItemID.PaladinsHammer,
                ItemID.ShadowbeamStaff, ItemID.MagnetSphere, ItemID.BlackBelt, ItemID.Tabi,
                ItemID.RifleScope, ItemID.PaladinsShield]);

            if (!NPC.downedGolemBoss)
                return;
            if (NPC.downedMartians)
                gear.AddRange([ItemID.XenoStaff, ItemID.LaserMachinegun, ItemID.Xenopopper]);
            if (NPC.downedHalloweenKing)
                gear.AddRange([ItemID.CandyCornRifle, ItemID.RavenStaff]);
            if (NPC.downedChristmasIceQueen)
                gear.Add(ItemID.NorthPole);
            if (NPC.downedChristmasSantank)
                gear.Add(ItemID.ChainGun);
        }

        internal (int Type, int Stack, bool Rare, bool Fish) Draw(bool guaranteedRare)
        {
            // The platinum finale preserves the gold gear-to-fish ratio (25:15).
            int roll = guaranteedRare ? Main.rand.Next(55, 95) : Main.rand.Next(100);
            if (roll < (silver ? 85 : 55) || roll >= 95)
            {
                var prize = roll >= 95 ? Pick(Gags) : roll < (silver ? 55 : 25) ? Pick(supplies) : Pick(materials);
                return (prize.Type, prize.Stack, false, false);
            }

            bool fishing = roll >= (silver ? 92 : 80);
            if (!fishing && classItems.Length != 0 && Main.rand.Next(10) < 4)
                return (Pick(classItems), 1, true, false);
            var early = fishing ? earlyFish : earlyGear;
            var normal = fishing ? fish : gear;
            int type = Pick(early.Count > 0 && Main.rand.Next(10) == 0 ? early : normal);
            return (type, 1, true, fishing);
        }

        private static T Pick<T>(IReadOnlyList<T> items) => items[Main.rand.Next(items.Count)];
    }
}
