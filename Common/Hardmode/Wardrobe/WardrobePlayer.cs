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
    private int chargeTime, hitDelay, shotDelay, frostDelay, furnaceDelay, shieldTime, shieldDelay, heartDelay;
    private bool activate;
    private Suit previous;
    private bool Owner => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer;
    private bool Has(Trinket items) => (Trinkets & items) != 0;

    public override void ResetEffects()
    {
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
        ForgetHistory();
    }

    public override void UpdateDead()
    {
        ResetEffects();
        ResetSuit();
        ResetMovement();
        activate = false;
    }

    public override void OnEnterWorld() => UpdateDead();

    private bool Ally(Player other) => other != Player && other.active && !other.dead && !other.ghost &&
        !Player.InOpposingTeam(other) && Player.team == other.team;

    private bool Share(Trinket item, int radius)
    {
        foreach (Player other in Main.ActivePlayers)
            if (Ally(other) && Player.WithinRange(other.Center, radius) &&
                (Has(item) || other.GetModPlayer<WardrobePlayer>().Has(item)))
                return true;
        return false;
    }

    public override void PostUpdateEquips()
    {
        if (Player.dead || Player.ghost)
            return;

        if (Has(Trinket.SpringShoes | Trinket.LeadBookmark))
            Player.noFallDmg = true;
        if (Owner && Share(Trinket.SharedSky, 512))
            Player.endurance += .06f;

        if (Main.netMode != NetmodeID.MultiplayerClient)
            RollDice();

        if (!Owner)
            return;

        if (Set != previous)
        {
            ResetSuit();
            previous = Set;
        }
        Tick(ref frostDelay);
        Tick(ref furnaceDelay);
        Tick(ref shotDelay);
        Tick(ref hitDelay);
        Tick(ref surge);
        Tick(ref furnace);
        Tick(ref shieldTime);
        Tick(ref shieldDelay);
        Tick(ref heartDelay);
        Tick(ref proofDelay);
        Tick(ref dashDelay);
        Tick(ref filmDelay);

        if (Player.CCed)
            activate = false;
        ApplySuit();
        activate = false;
        if (Has(Trinket.PermafrostCore) && frostDelay == 0)
        {
            frostDelay = 60;
            int count = 0;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!npc.CanBeChasedBy() || !npc.WithinRange(Player.Center, 320))
                    continue;
                Fire(npc, Player.Center, 75, Shot.Frost);
                if (++count >= 3)
                    break;
            }
        }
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
                Player.ignoreWater = Player.gills = true;
                break;
            case Suit.Siren:
                Player.maxMinions += 2;
                if (pearls < 3 && ++chargeTime >= 240)
                {
                    chargeTime = 0;
                    pearls++;
                }
                MaintainCompanions(pearls);
                if (surge > 0)
                    Player.GetDamage(DamageClass.Generic) += .2f;
                break;
            case Suit.Heavy:
                Player.noKnockback = true;
                if (furnace > 0)
                {
                    Player.endurance += .15f;
                    AutoFire(Shot.Molten, 96, 18);
                }
                break;
            case Suit.Grove:
                Player.maxMinions += 2;
                Player.lifeRegen += 2 * Math.Min(3, Player.ownedProjectileCounts[ModContent.ProjectileType<ParasiticBud>()]);
                break;
            case Suit.Sun:
                if (Main.dayTime)
                    Player.GetDamage(DamageClass.Generic) += .15f;
                if (!Main.dayTime || Main.eclipse)
                {
                    Player.statDefense += 12;
                    Player.lifeRegen += 6;
                }
                if (Main.eclipse)
                    AutoFire(Shot.Molten, 112, 36);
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
                    furnaceDelay = 1440;
                    furnace = 600;
                }
                if (furnace > 0)
                {
                    Player.GetDamage(DamageClass.Generic) += .3f;
                    Player.statDefense -= 16;
                }
                break;
            case Suit.Pact:
                if (activate)
                {
                    pact = (pact + 1) % 3;
                    Notify("Pact" + pact);
                }
                if (pact == 0)
                {
                    Player.GetCritChance(DamageClass.Generic) += 12;
                    Player.treasureMagnet = true;
                }
                else if (pact == 1)
                {
                    Player.GetDamage(DamageClass.Generic) += .25f;
                    Player.statDefense -= 12;
                }
                else
                {
                    Player.endurance += .08f;
                    Player.lifeRegen += 10;
                }
                break;
        }
    }

    private void Notify(string key)
    {
        if (Owner)
            CombatText.NewText(Player.Hitbox, Color.LightSkyBlue, Language.GetTextValue("Mods.FracturedRefrain.Wardrobe." + key));
    }

    // Authority timers are independent of unequipping or clearing a buff.
    private int honeyDelay, diceDelay = 1200;

    private void RollDice()
    {
        Tick(ref honeyDelay);
        if (!Has(Trinket.DevilDice))
        {
            diceDelay = 1200;
            return;
        }
        if (--diceDelay > 0)
            return;
        diceDelay = 1200;
        int buff = Main.rand.Next(6) switch
        {
            0 => BuffID.Wrath,
            1 => BuffID.Rage,
            2 => BuffID.Ironskin,
            3 => BuffID.Endurance,
            4 => BuffID.Regeneration,
            _ => BuffID.Swiftness
        };
        Grant(Player, buff, diceDelay);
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
        if (info.PvP || info.Damage <= 0)
            return;
        if (Main.netMode != NetmodeID.MultiplayerClient && Has(Trinket.HoneyHarness) && honeyDelay == 0)
        {
            honeyDelay = 600;
            Grant(Player, BuffID.Honey, 360);
            foreach (Player other in Main.ActivePlayers)
                if (Ally(other) && Player.WithinRange(other.Center, 480))
                    Grant(other, BuffID.Honey, 360);
        }

        if (!Owner)
            return;
        if (Set == Suit.Heavy && furnace == 0 && (heat += info.Damage) >= 120)
        {
            heat = 0;
            furnace = 480;
            Notify("Fired");
        }
        if (Set == Suit.Siren && pearls > 0)
        {
            pearls--;
            surge = 240;
        }
        if (Set == Suit.Wake && Variant == 1 && souls > 0)
            souls--;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (!Owner || modifiers.PvP)
            return;
        if (Set == Suit.Siren && pearls > 0)
            modifiers.FinalDamage *= .75f;
        if (Set == Suit.Wake && Variant == 1 && souls > 0)
            modifiers.FinalDamage *= .7f;
        if (Has(Trinket.SecondHeart | Trinket.MagmaVentricle))
            modifiers.ModifyHurtInfo += Absorb;
    }

    private void Absorb(ref Player.HurtInfo hit)
    {
        if (hit.Cancelled || hit.Damage <= 1)
            return;
        if (Has(Trinket.MagmaVentricle) && shieldTime > 0)
        {
            shieldTime = 0;
            hit.Damage = Math.Max(1, hit.Damage - 50);
        }
        else if (Has(Trinket.SecondHeart) && heartDelay == 0 && Player.statLife < .35f * Player.statLifeMax2)
        {
            heartDelay = 1500;
            hit.Damage = Math.Max(1, hit.Damage - 80);
        }
    }
}
