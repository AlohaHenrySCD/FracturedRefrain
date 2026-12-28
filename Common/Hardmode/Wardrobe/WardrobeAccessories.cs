using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

public sealed partial class WardrobePlayer
{
    private int heartRegen, honeyPulse = 1200;

    private void ApplyAccessories()
    {
        if (Has(Trinket.SpringShoes | Trinket.LeadBookmark))
            Player.noFallDmg = true;
        if (Has(Trinket.SpringShoes))
            Player.moveSpeed += .08f;
        if (Has(Trinket.SkyStroll))
            Player.wingTimeMax = (int)(Player.wingTimeMax * 1.18f);
        if (Has(Trinket.FrameThirteen))
            Player.moveSpeed += .06f;
        if (Has(Trinket.SecondHeart))
            Player.statLifeMax2 += 25;
        if (Has(Trinket.PermafrostCore))
        {
            Player.GetDamage(DamageClass.Generic) += .06f;
            Player.buffImmune[BuffID.Frozen] = Player.buffImmune[BuffID.Chilled] = true;
        }

        if (!Owner)
            return;
        if (heartRegen > 0 && Has(Trinket.SecondHeart))
            Player.lifeRegen += 4;
        Tick(ref heartRegen);
        bool linked = Share(Trinket.SharedSky, AccessoryRules.SkyRange);
        Player.endurance += AccessoryRules.Protection(Has(Trinket.SharedSky), linked);
        if (linked)
        {
            Player.lifeRegen += 2;
            if (Main.GameUpdateCount % 18 == 0)
                Dust.NewDustPerfect(Player.Top, DustID.BlueTorch, -Vector2.UnitY).noGravity = true;
        }
    }

    private void UpdateHoney()
    {
        Tick(ref honeyDelay);
        if (!Has(Trinket.HoneyHarness))
        {
            honeyPulse = 1200;
            return;
        }
        if (--honeyPulse == 0)
        {
            honeyPulse = 1200;
            ShareHoney();
        }
    }

    private void ShareHoney()
    {
        if (honeyDelay > 0)
            return;
        honeyDelay = 1;
        Grant(Player, BuffID.Honey, 360);
        foreach (Player other in Main.ActivePlayers)
            if (Ally(other) && AccessoryRules.InRange(Vector2.DistanceSquared(Player.Center, other.Center), AccessoryRules.HoneyRange))
                Grant(other, BuffID.Honey, 360);
    }

    private void UpdateFrost()
    {
        if (!Has(Trinket.PermafrostCore))
            return;
        NPC target = frostDelay == 0 ? Nearest(Player.Center, 320) : null;
        if (frostDelay == 0)
            frostDelay = target == null ? 10 : 150;
        for (int i = 0; i < 3; i++)
        {
            Vector2 point = Player.Center + ((Main.GameUpdateCount % 180) * MathHelper.TwoPi / 180 + i * MathHelper.TwoPi / 3).ToRotationVector2() * 32;
            if (Main.GameUpdateCount % 6 == 0)
                Dust.NewDustPerfect(point, DustID.IceTorch, Vector2.Zero).noGravity = true;
            if (target != null)
                Fire(target, point, 55, Shot.Frost);
        }
    }

    private PlayerDeathReason pendingHeart;

    private void AbsorbHeart(ref Player.HurtInfo hit)
    {
        int remaining = AccessoryRules.RemainingDamage(hit.Damage);
        if (remaining > 0)
        {
            // Dodges run after ModifyHurtInfo and skip OnHurt.
            hit.Damage = remaining;
            pendingHeart = hit.DamageSource;
            return;
        }

        // As with the Triad shield, cancellation bypasses normal hurt immunity.
        hit.Cancelled = true;
        int frames = (hit.Damage == 1 ? 20 : 40) * (Player.longInvince ? 2 : 1);
        if (hit.CooldownCounter == ImmunityCooldownID.General)
        {
            Player.immune = true;
            Player.immuneTime = frames;
        }
        else if ((uint)hit.CooldownCounter < Player.hurtCooldowns.Length)
            Player.hurtCooldowns[hit.CooldownCounter] = frames;
        TriggerHeart();
    }

    private void TriggerHeart()
    {
        heartDelay = 1800;
        heartRegen = 180;
        for (int i = 0; i < 12; i++)
            Dust.NewDustPerfect(Player.Center, DustID.RedTorch,
                (i * MathHelper.TwoPi / 12).ToRotationVector2() * 3).noGravity = true;
    }
}
