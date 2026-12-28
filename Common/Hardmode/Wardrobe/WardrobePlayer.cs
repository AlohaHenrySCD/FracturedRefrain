using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

public sealed partial class WardrobePlayer : ModPlayer
{
    internal Suit Set;
    internal int Variant;
    internal Trinket Trinkets;

    // Combat meters and input are consumed by their owner only. No peer reads these.
    private int charge, heat, pearls, souls, pact, furnace, surge;
    private int chargeTime, hitDelay, shotDelay, frostDelay, furnaceDelay, trailTime, shieldDelay, heartDelay;
    private bool activate;
    private Suit previous;
    private bool Owner => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer;
    private bool Has(Trinket items) => (Trinkets & items) != 0;

    public override void ResetEffects()
    {
        pendingShieldHeal = false;
        pendingHeart = null;
        Set = Suit.None;
        Variant = 0;
        Trinkets = 0;
    }

    public override void ArmorSetBonusActivated() => activate = Owner;

    private static void Tick(ref int timer)
    {
        if (timer > 0)
            timer--;
    }

    private void ResetSuit()
    {
        charge = heat = pearls = souls = pact = furnace = surge = chargeTime = 0;
        ResetExploration();
        greedy = false;
        hunger = chain = 0;
        ForgetHistory();
    }

    public override void UpdateDead()
    {
        ResetEffects();
        ResetSuit();
        ResetMasque();
        ResetMovement();
        activate = false;
    }

    public override void OnEnterWorld() => UpdateDead();

    private bool Ally(Player other) => other != Player && other.active && !other.dead && !other.ghost &&
        !Player.InOpposingTeam(other) && Player.team == other.team;

    private bool Share(Trinket item, int radius)
    {
        foreach (Player other in Main.ActivePlayers)
            if (Ally(other) && AccessoryRules.InRange(Vector2.DistanceSquared(Player.Center, other.Center), radius) &&
                (Has(item) || other.GetModPlayer<WardrobePlayer>().Has(item)))
                return true;
        return false;
    }

    public override void PostUpdateEquips()
    {
        if (Player.dead || Player.ghost)
            return;

        UpdateMasque();
        ApplyAccessories();
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            UpdateHoney();
            RollDice();
        }

        if (!Owner)
            return;

        if (Set != previous)
        {
            ResetSuit();
            previous = Set;
        }
        Tick(ref glowCooldown);
        Tick(ref bloomDelay);
        Tick(ref manualDelay);
        Tick(ref frostDelay);
        Tick(ref furnaceDelay);
        Tick(ref shotDelay);
        Tick(ref hitDelay);
        Tick(ref scytheDelay);
        Tick(ref surge);
        Tick(ref furnace);
        Tick(ref trailTime);
        Tick(ref shieldDelay);
        Tick(ref heartDelay);
        Tick(ref proofDelay);
        Tick(ref dashDelay);
        Tick(ref filmDelay);

        if (Player.CCed)
            activate = false;
        ApplySuit();
        FoundryAccessories();
        activate = false;
        UpdateFrost();
    }

    private void ApplySuit()
    {
        switch (Set)
        {
            case Suit.Scale:
                if (charge < 90 && Player.velocity.LengthSquared() >= 9f && ++charge == 90)
                    Notify("Charged");
                break;
            case Suit.Tao:
                Player.statManaMax2 += 60;
                Player.maxMinions++;
                MaintainCompanions(3);
                break;
            case Suit.Diver:
                Player.ignoreWater = Player.gills = Player.accFlipper = true;
                if (Player.dashType != 0 && Player.dashDelay < 0 && dashDelay == 0)
                {
                    surge = 120;
                    dashDelay = 38;
                }
                if (surge > 0)
                {
                    Player.moveSpeed += .15f;
                    Player.GetAttackSpeed(DamageClass.Generic) += .1f;
                    Player.GetCritChance(DamageClass.Generic) += 10;
                }
                break;
            case Suit.Siren:
                Player.maxMinions += 2;
                CoastRules.Recharge(ref pearls, ref chargeTime);
                MaintainCompanions(pearls);
                break;
            case Suit.Heavy:
                Player.noKnockback = true;
                if (activate && furnace == 0 && manualDelay == 0) Ignite();
                if (furnace > 0)
                {
                    Player.endurance += .15f;
                    Player.GetDamage(DamageClass.Melee) += .20f;
                }
                break;
            case Suit.Magnet:
                if (surge > 0) Player.moveSpeed += .12f;
                break;
            case Suit.Grove:
                Player.maxMinions += 3;
                break;
            case Suit.Sun:
            case Suit.Wake:
                UpdateExploration();
                break;
            case Suit.Masque:
                switch (Variant)
                {
                    case 0:
                        Player.GetDamage(DamageClass.Melee) += .2f;
                        Player.GetAttackSpeed(DamageClass.Melee) += .12f;
                        break;
                    case 1:
                        Player.GetDamage(DamageClass.Magic) += .2f;
                        Player.manaCost -= .18f;
                        break;
                    case 2:
                        Player.GetDamage(DamageClass.Ranged) += .2f;
                        Player.GetCritChance(DamageClass.Ranged) += 10;
                        break;
                    case 3:
                        Player.GetDamage(DamageClass.Summon) += .2f;
                        Player.maxMinions += 3;
                        break;
                }
                break;
            case Suit.Proof:
                if (activate && proofDelay == 0 && TryRewind(false))
                    proofDelay = 1800;
                break;
            case Suit.Kiln:
                if (activate && furnaceDelay == 0)
                {
                    Notify("Fired");
                    furnaceDelay = FoundryRules.Recharge;
                    furnace = FoundryRules.Duration;
                }
                if (furnace > 0)
                {
                    Player.GetDamage(DamageClass.Melee) += FoundryRules.Melee;
                    Player.GetAttackSpeed(DamageClass.Melee) += FoundryRules.Speed;
                    Player.noKnockback = true;
                    Player.statDefense -= FoundryRules.Defense;
                }
                break;
            case Suit.Pact:
                if (activate)
                {
                    pact = (pact + 1) % 3;
                    hunger = chain = 0;
                    Notify("Pact" + pact);
                }
                ApplyPact();
                break;
        }
    }

    private void Notify(string key)
    {
        if (Owner)
            CombatText.NewText(Player.Hitbox, Color.LightSkyBlue, Language.GetTextValue("Mods.FracturedRefrain.Wardrobe." + key));
    }

    // Authority timers are independent of unequipping or clearing a buff.
    private int honeyDelay, diceDelay = 900;

    private void RollDice()
    {
        if (!Has(Trinket.DevilDice))
        {
            diceDelay = 900;
            return;
        }
        if (--diceDelay > 0)
            return;
        diceDelay = 900;
        Grant(Player, FoundryBoon.Roll(), diceDelay);
    }

    private static void Grant(Player target, int type, int duration)
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.AddPlayerBuff, target.whoAmI, -1, null, target.whoAmI, type, duration);
        else if (Main.netMode == NetmodeID.SinglePlayer)
            target.AddBuff(type, duration);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        pendingShieldHeal = false;
        bool heartHit = pendingHeart != null && ReferenceEquals(pendingHeart, info.DamageSource);
        pendingHeart = null;
        if (info.PvP || info.Damage <= 0)
            return;
        if (Main.netMode != NetmodeID.MultiplayerClient && Has(Trinket.HoneyHarness))
            ShareHoney();

        if (!Owner)
            return;
        if (heartHit) TriggerHeart();
        if (Set == Suit.Heavy) AddPressure(true);
        if (Set == Suit.Siren)
            CoastRules.Spend(ref pearls);
        if (CanSpendShield) BreakShield();
    }

    public override void PostHurt(Player.HurtInfo info)
    {
        if (Owner && ExplorationRules.ClaimShieldHeal(ref pendingShieldHeal, Player.statLife, Player.dead))
            Player.Heal(6);
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        pendingHeart = null;
        if (!Owner || modifiers.PvP)
            return;
        if (Set == Suit.Pact && pact == 1)
            modifiers.FinalDamage *= FoundryRules.Taken;
        if (Set == Suit.Siren && pearls > 0)
            modifiers.FinalDamage *= .75f;
        if (CanSpendShield) modifiers.FinalDamage *= .65f;
        if (Has(Trinket.SecondHeart | Trinket.MagmaVentricle))
            modifiers.ModifyHurtInfo += Absorb;
    }

    private void Absorb(ref Player.HurtInfo hit)
    {
        if (hit.Cancelled || hit.Damage <= 0)
            return;
        if (hit.Damage > 1 && Has(Trinket.MagmaVentricle) && shieldDelay == 0)
        {
            shieldDelay = 720;
            hit.Damage = FoundryRules.Reduced(hit.Damage);
            Sparks(Player.Center, 90);
        }
        else if (Has(Trinket.SecondHeart) && AccessoryRules.CanAbsorb(Player.statLife, Player.statLifeMax2, heartDelay))
            AbsorbHeart(ref hit);
    }
}
