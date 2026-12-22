using System;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Armor;

public sealed class ArmorBalancePlayer : ModPlayer
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    private bool meteor;
    private bool vortexStealth;

    public override void ResetEffects() => meteor = vortexStealth = false;

    public override void PostUpdateBuffs()
    {
        // Boosters also affect allies who picked them up without the armor equipped.
        Player.GetDamage(DamageClass.Generic) -= 0.075f * Player.nebulaLevelDamage;
        // Vanilla adds 6 regen units per level. Two units restore one HP per second.
        Player.lifeRegen -= Player.nebulaLevelLife switch { 1 => 2, 2 => 4, 3 => 8, _ => 0 };
        if (Player.beetleOffense)
            Player.GetAttackSpeed(DamageClass.Melee) -= 0.05f * Player.beetleOrbs;
    }

    public override void PostUpdateEquips()
    {
        // Vanilla zeroes the multiplier before ModifyManaCost. Clear only the Meteor set flag.
        if (Player.spaceGun && Player.armor[0].type == ItemID.MeteorHelmet)
        {
            meteor = true;
            Player.spaceGun = false;
            Player.setBonus = ArmorBalanceItem.Text("Meteor");
        }

        if (Player.setSolar)
            Player.endurance -= 0.12f;

        // The vanilla stealth branches are mutually exclusive. Mounting cancels Vortex
        // after its last stat increase, so remember which branch will run this frame.
        vortexStealth = Player.setVortex && Player.vortexStealthActive && !Player.shroomiteStealth &&
            Player.inventory[Player.selectedItem].type != ItemID.PsychoKnife;

        // The Spectre damage budget normally recovers 400 per second. Limit it to 240.
        if (Player.ghostDmg > 0f)
            Player.ghostDmg += 160f / 60f;
    }

    public override void ModifyManaCost(Item item, ref float reduce, ref float mult)
    {
        if (meteor && item.type is ItemID.SpaceGun or ItemID.ZapinatorGray or ItemID.ZapinatorOrange or
            ItemID.BeeGun or ItemID.BubbleGun or ItemID.ChargedBlasterCannon or ItemID.HeatRay or
            ItemID.LaserMachinegun or ItemID.LaserRifle or ItemID.LeafBlower or ItemID.RainbowGun or ItemID.WaspGun)
            mult *= 0.33f;
    }

    public override void PostUpdateMiscEffects()
    {
        if (!vortexStealth)
            return;
        float fraction = 1f - Player.stealth;
        Player.GetDamage(DamageClass.Ranged) -= 0.4f * fraction;
        Player.GetCritChance(DamageClass.Ranged) += (int)(15f * fraction) - (int)(20f * fraction);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        // Vanilla applies both shields multiplicatively after ModifyHurt. Replace those
        // factors with additive DR using the current charges, even on a second hit this tick.
        bool solar = Player.setSolar && Player.solarShields > 0;
        int beetles = Player.beetleDefense ? Player.beetleOrbs : 0;
        float remaining = 1f - Player.endurance;
        if ((!solar && beetles == 0) || remaining <= 0f)
            return;

        float vanilla = remaining * (solar ? 0.8f : 1f) * (1f - 0.15f * beetles);
        float adjusted = Math.Max(0f, remaining - (solar ? 0.25f : 0f) - 0.10f * beetles);
        modifiers.FinalDamage *= adjusted / vanilla;
    }
}

public sealed class SpectreMaskOrb : GlobalProjectile
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.type == ProjectileID.SpectreWrath;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        // Spawned on the attacking player. SyncProjectile carries the reduced damage.
        if (source.Context != "SetBonus_GhostHurt")
            return;
        projectile.originalDamage = projectile.damage = Math.Max(1, projectile.damage / 2);
    }
}
