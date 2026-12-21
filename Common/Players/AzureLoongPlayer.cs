using FracturedRefrain.Content.Buffs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class AzureLoongPlayer : ModPlayer
{
    internal bool thunderInfused; // Reserved for future thunder interactions.
    internal bool windstride;

    internal bool thorns;
    internal int strikeCooldown;

    private bool ThornsReady => thorns && !Player.HasBuff<ThunderThornsCooldownBuff>();

    public override void ResetEffects() => thunderInfused = windstride = thorns = false;

    public override void PreUpdate()
    {
        if (strikeCooldown > 0)
            strikeCooldown--;
    }

    internal void StartThornsCooldown() =>
        Player.AddBuff(ModContent.BuffType<ThunderThornsCooldownBuff>(), 1800);

    public override bool FreeDodge(Player.HurtInfo info)
    {
        int index = info.DamageSource.SourceNPCIndex;
        if (Player.whoAmI != Main.myPlayer || !ThornsReady || index < 0 || index >= Main.maxNPCs)
            return false;

        StartThornsCooldown();
        Player.velocity = (Player.Center - Main.npc[index].Center).SafeNormalize(-Vector2.UnitY) * 12f;
        Player.SetImmuneTimeForAllTypes(30);
        Projectile.NewProjectile(Player.GetSource_Misc("ThunderThorns"), Player.Center, Vector2.Zero,
            ModContent.ProjectileType<ThunderThornsPulse>(), 60, 6f, Player.whoAmI);
        return true;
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
            Player.GetDamage(DamageClass.Generic) += 0.05f;
        if (windstride)
        {
            Player.buffImmune[BuffID.WindPushed] = true;
            Player.windPushed = false;
            Player.moveSpeed += 0.05f;
        }
    }
}
