using FracturedRefrain.Content.Buffs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class AzureLoongPlayer : ModPlayer
{
    internal bool thunderInfused;
    internal bool windstride;

    internal bool thorns;
    internal int strikeCooldown;
    private int infusionCooldown, sprintTicks;

    private bool ThornsReady => thorns && !Player.HasBuff<ThunderThornsCooldownBuff>();

    public override void ResetEffects() => thunderInfused = windstride = thorns = false;

    public override void PreUpdate()
    {
        if (strikeCooldown > 0)
            strikeCooldown--;
        if (infusionCooldown > 0)
            infusionCooldown--;
        if (sprintTicks > 0)
            sprintTicks--;
    }

    internal void StartThornsCooldown()
    {
        Player.AddBuff(ModContent.BuffType<ThunderThornsCooldownBuff>(), 24 * 60);
        sprintTicks = 120;
    }

    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer ||
            !ThornsReady || !info.Dodgeable || info.Damage < 40)
            return false;

        StartThornsCooldown();
        Player.SetImmuneTimeForAllTypes(30);
        Projectile.NewProjectile(Player.GetSource_Misc("ThunderThorns"), Player.Center, Vector2.Zero,
            ModContent.ProjectileType<ThunderThornsPulse>(), 60, 6f, Player.whoAmI);
        return true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!thunderInfused || infusionCooldown > 0 || damageDone <= 0 || target.friendly ||
            Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            return;

        // Set before spawning. The arc expires well before it could trigger another discharge.
        infusionCooldown = 90;
        LoongArc.Infuse(Player, target);
    }

    public override void PostUpdateRunSpeeds()
    {
        if (sprintTicks <= 0)
            return;
        Player.maxRunSpeed += 2f;
        Player.accRunSpeed += 2f;
        Player.runAcceleration *= 1.5f;
    }

    public override void PostUpdateEquips()
    {
        if (Main.netMode != NetmodeID.Server && thorns && Main.rand.NextBool(ThornsReady ? 3 : 15))
        {
            Vector2 offset = Main.rand.NextVector2CircularEdge(16, 26);
            int dust = Main.rand.NextBool() ? DustID.Electric : DustID.GoldFlame;
            Dust.NewDustPerfect(Player.Center + offset, dust, Player.velocity * 0.2f,
                Scale: ThornsReady ? 0.85f : 0.45f).noGravity = true;
        }

        if (thunderInfused)
            Player.GetDamage(DamageClass.Generic) += 0.06f;
        if (sprintTicks > 0)
            Player.moveSpeed += 0.45f;
        if (windstride)
        {
            Player.buffImmune[BuffID.WindPushed] = true;
            Player.windPushed = false;
            Player.moveSpeed += 0.05f;
            Player.jumpSpeedBoost += 1.2f;
        }
    }
}
