using System;
using FracturedRefrain.Common.Hardmode.Arsenal;
using FracturedRefrain.Common.Hardmode.ForgeArms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

public sealed partial class WardrobePlayer
{
    private int hunger, chain, feastDelay, flareDelay, sparkDelay, crestDelay;
    private bool greedy;

    public override void Load() => On_Player.Heal += PactHeal;
    public override void Unload() => On_Player.Heal -= PactHeal;

    private static void PactHeal(On_Player.orig_Heal orig, Player player, int amount)
    {
        if (amount > 0 && player.TryGetModPlayer(out WardrobePlayer gear) && (gear.greedy || player.HasBuff<GreedMark>()))
            amount = FoundryRules.Reduced(amount);
        orig(player, amount);
    }

    public override void GetHealLife(Item item, bool quickHeal, ref int healValue)
    {
        if (greedy && healValue > 0)
            healValue = FoundryRules.Reduced(healValue);
    }

    public override void GetHealMana(Item item, bool quickHeal, ref int healValue)
    {
        if (greedy && healValue > 0)
            healValue = FoundryRules.Reduced(healValue);
    }

    public override void NaturalLifeRegen(ref float regen)
    {
        if (Set == Suit.Kiln && furnace > 0)
            regen = 0;
        else if (greedy && regen > 0)
            regen *= .65f;
    }

    public override void UpdateLifeRegen()
    {
        if (Set == Suit.Kiln && furnace > 0)
        {
            Player.lifeRegen = Math.Min(0, Player.lifeRegen);
            Player.palladiumRegen = false;
        }
        else if (greedy && Player.lifeRegen > 0)
            Player.lifeRegen = FoundryRules.Reduced(Player.lifeRegen);
    }

    private void ApplyPact()
    {
        // Native player buffs expose the current pact to incoming heal projectiles.
        int mark = pact switch
        {
            0 => ModContent.BuffType<GreedMark>(),
            1 => ModContent.BuffType<PrideMark>(),
            _ => ModContent.BuffType<GluttonyMark>()
        };
        Player.AddBuff(mark, 2, quiet: true);
        if (pact == 0)
        {
            Player.GetCritChance(DamageClass.Generic) += FoundryRules.GreedCrit;
            Player.manaCost += FoundryRules.ManaPenalty;
        }
        else if (pact == 1)
        {
            Player.GetDamage(DamageClass.Generic) += FoundryRules.Pride;
            Player.GetArmorPenetration(DamageClass.Generic) += FoundryRules.Pierce;
            Player.statDefense -= FoundryRules.Defense;
        }
        else
        {
            Player.GetDamage(DamageClass.Generic) += FoundryRules.Gluttony;
            bool combat = false;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.friendly || npc.CountsAsACritter || npc.type == NPCID.TargetDummy ||
                    !npc.WithinRange(Player.Center, npc.boss ? 2400 : 800) ||
                    (!npc.boss && !npc.CanBeChasedBy()))
                    continue;
                bool visible = !npc.boss && Player.townNPCs < 3 &&
                    Collision.CanHitLine(Player.position, Player.width, Player.height, npc.position, npc.width, npc.height);
                combat = FoundryRules.Threat(npc.boss, Player.townNPCs, visible);
                if (combat) break;
            }
            hunger = FoundryRules.Hunger(hunger, combat);
            if (!combat || hunger >= 210)
                chain = 0;
            if (hunger >= 210)
            {
                Player.moveSpeed -= .12f;
                int before = Player.statLife;
                Player.statLife = FoundryRules.Drain(before, hunger);
                if (Owner && Player.statLife < before)
                    CombatText.NewText(Player.Hitbox, CombatText.DamagedFriendly, before - Player.statLife);
                if (hunger == 210) Notify("Hunger");
            }
        }
    }

    internal static bool Eligible(Item item) => item.ModItem is ForgeWeapon or UniversalRoar or
        SiegeBreaker or ReverseEngineering or MaxwellBox or WarFactory;

    public override float UseSpeedMultiplier(Item item) => Has(Trinket.Quench) && Eligible(item) ? 1.12f : 1;

    public override void ModifyWeaponCrit(Item item, ref float crit)
    {
        if (Has(Trinket.Quench) && Eligible(item))
            crit += 12;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsStrawTarget(target)) modifiers.CritDamage *= 1.12f;
        if (Has(Trinket.DevilDice) && Player.HasBuff<DiceRuin>())
            modifiers.CritDamage += FoundryRules.CriticalDamage;
    }

    private void FoundryAccessories()
    {
        greedy = Set == Suit.Pact && pact == 0;
        Tick(ref feastDelay);
        Tick(ref flareDelay);
        Tick(ref sparkDelay);
        Tick(ref crestDelay);
        if (Has(Trinket.MagmaVentricle))
        {
            Player.GetArmorPenetration(DamageClass.Generic) += 10;
            if ((trailTime > 0 || Player.dashDelay < 0) && Main.GameUpdateCount % 5 == 0)
                Sparks(Player.Bottom, 36, true);
        }
        if (Has(Trinket.Quench))
        {
            Player.GetDamage(DamageClass.Generic) += .10f;
            Player.GetArmorPenetration(DamageClass.Generic) += 10;
        }
        if (!Has(Trinket.DevilDice)) return;
        Player.GetDamage(DamageClass.Generic) += .06f;
        Player.GetCritChance(DamageClass.Generic) += 6;
        if (Player.HasBuff<DiceTempo>()) Player.GetAttackSpeed(DamageClass.Generic) += FoundryRules.Tempo;
        if (Player.HasBuff<DiceFlight>()) Player.moveSpeed += FoundryRules.Flight;
        if (Player.HasBuff<DicePierce>()) Player.GetArmorPenetration(DamageClass.Generic) += FoundryRules.ArmorPierce;
        if (Player.HasBuff<DiceGuard>()) Player.endurance += FoundryRules.Guard;
    }

    private void Sparks(Vector2 center, int damage, bool trail = false) =>
        Projectile.NewProjectile(Player.GetSource_Misc("Foundry"), center, Vector2.Zero,
            ModContent.ProjectileType<ForgeBurst>(), damage, 2, Player.whoAmI, trail ? 1 : 0);

    private void FoundryHit(NPC target, NPC.HitInfo hit, int damage, bool melee, bool eligible)
    {
        if (!Owner || Player.dead || damage <= 0 || target.friendly || target.CountsAsACritter ||
            target.type == NPCID.TargetDummy || target.lifeMax <= 5)
            return;
        if (Set == Suit.Kiln && furnace > 0 && melee && sparkDelay == 0)
        {
            sparkDelay = 10;
            Sparks(target.Center, 65);
        }
        if (Has(Trinket.Quench) && eligible && hit.Crit && crestDelay == 0)
        {
            crestDelay = 15;
            Sparks(target.Center, 75);
        }
        if (Set != Suit.Pact) return;
        // Reuse the resolved hit's damage variance without another network roll.
        if (pact == 0 && hit.Crit && flareDelay == 0 && hit.Damage % 3 == 0)
        {
            flareDelay = 24;
            Projectile.NewProjectile(Player.GetSource_Misc("Greed"), Player.Center,
                (target.Center - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction) * 11, ModContent.ProjectileType<DemonFlare>(), 105, 2, Player.whoAmI);
        }
        if (pact != 2) return;
        hunger = 0;
        if ((++chain < 5 && target.life > 0) || feastDelay > 0) return;
        chain = 0;
        feastDelay = 45;
        Player.Heal(4);
        int mana = Math.Clamp(Player.statManaMax2 - Player.statMana, 0, 8);
        Player.statMana += mana;
        if (mana > 0) Player.ManaEffect(mana);
    }
}

// Preserve the firing weapon across ammo and child shots, even after swapping hotbar slots.
public sealed class QuenchSource : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    internal bool Eligible;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        Eligible = source switch
        {
            EntitySource_ItemUse use => WardrobePlayer.Eligible(use.Item),
            EntitySource_Parent { Entity: Projectile parent } => parent.GetGlobalProjectile<QuenchSource>().Eligible,
            _ => false
        };
    }
}

public sealed class DemonFlare : ForgeShot
{
    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.Fireball;
    public override void SetDefaults() => SetShot(DamageClass.Generic, 16, 100, 1);
    public override void AI()
    {
        NPC target = WardrobePlayer.Nearest(Projectile.Center, 600);
        if (target != null)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 15, .15f);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Mine) ForgeBurst.Spawn(Projectile, Projectile.Center);
    }
}

public abstract class FoundryBoon : ModBuff
{
    public override string LocalizationCategory => "Wardrobe.Buffs";
    public override string Texture => "Terraria/Images/Buff_" + BuffID.Wrath;
    public override void SetStaticDefaults() => Main.buffNoSave[Type] = true;

    internal static int Roll() => Main.rand.Next(FoundryRules.Faces) switch
    {
        0 => ModContent.BuffType<DiceRuin>(),
        1 => ModContent.BuffType<DiceTempo>(),
        2 => ModContent.BuffType<DiceFlight>(),
        3 => ModContent.BuffType<DicePierce>(),
        _ => ModContent.BuffType<DiceGuard>()
    };
}

public sealed class GreedMark : FoundryBoon { }
public sealed class PrideMark : FoundryBoon { }
public sealed class GluttonyMark : FoundryBoon { }

public sealed class DiceRuin : FoundryBoon { }
public sealed class DiceTempo : FoundryBoon { }
public sealed class DiceFlight : FoundryBoon { }
public sealed class DicePierce : FoundryBoon { }
public sealed class DiceGuard : FoundryBoon { }

// Vanilla life-steal projectiles directly add ai[1] life without calling Player.Heal.
// Only their owner resolves the heal. Restore the original payload between AI steps.
public sealed class PactLeech : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private float original;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        lateInstantiation && entity.type is ProjectileID.VampireHeal or ProjectileID.SpiritHeal;

    public override bool PreAI(Projectile projectile)
    {
        int recipient = (int)projectile.ai[0];
        if (projectile.owner == Main.myPlayer && Main.netMode != NetmodeID.Server &&
            (uint)recipient < Main.maxPlayers && Main.player[recipient].HasBuff<GreedMark>() && projectile.ai[1] > 0)
        {
            original = projectile.ai[1];
            projectile.ai[1] = FoundryRules.Reduced((int)original);
        }
        return true;
    }

    public override void PostAI(Projectile projectile)
    {
        if (original <= 0) return;
        projectile.ai[1] = original;
        original = 0;
    }
}
