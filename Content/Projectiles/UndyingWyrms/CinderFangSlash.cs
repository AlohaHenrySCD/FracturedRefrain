using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class CinderFangSlash : WyrmPlayerShot
{
    internal const int Heavy = 1, Fang = 2;
    private const int Splash = 3, Ring = 4;
    private int Mode => (int)Projectile.ai[0];
    internal override bool Derived => Mode >= Fang;
    internal override int MarkSoul => Mode is Heavy or Fang or Ring ? 0 : -1;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 7;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Defaults(44, 52, DamageClass.Melee, -1);
        Projectile.penetrate = 3;
    }

    public override void AI()
    {
        if (Mode >= Splash)
        {
            if (Projectile.localAI[0]++ == 0)
            {
                Projectile.timeLeft = 10;
                Projectile.penetrate = -1;
                WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(0), Mode == Ring ? 16 : 7);
            }
            return;
        }
        if (Mode == Fang)
            Home(34, .14f, 680);
        else if (Mode == Heavy && ++Projectile.localAI[0] > 4)
            Home(30, .03f, 420);
        Projectile.rotation = Projectile.velocity.ToRotation();
        Glow(0);
    }

    public override bool? CanHitNPC(NPC target) =>
        Mode >= Splash && (Projectile.timeLeft < 8 || UndyingTriadMarkNPC.Body(target).whoAmI == Projectile.ai[1])
            ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Mode >= Splash ? WyrmArt.Band(targetHitbox, Projectile.Center, 0, Mode == Ring ? 300 : 164) : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Local || Mode >= Fang || damageDone <= 0)
            return;

        var state = Owner.GetModPlayer<TriadSoulCorePlayer>();
        state.Fangs = Math.Min(3, state.Fangs + 1);
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, Vector2.Zero, Type,
            Projectile.damage / 2, 2, Projectile.owner, Mode == Heavy ? Ring : Splash,
            UndyingTriadMarkNPC.Body(target).whoAmI);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color soul = WyrmArt.Soul(0);
        if (Mode >= Splash)
        {
            float fade = Projectile.timeLeft / 10f;
            WyrmStripDrawer.DrawRing(Projectile.Center, (1 - fade * fade) * (Mode == Ring ? 150 : 82),
                12 * fade, soul * fade);
            return false;
        }
        if (Mode == Fang)
        {
            WyrmStripDrawer.DrawTrail(Projectile, soul, 34);
            WyrmArt.Light("SoftGlow", Projectile.Center, soul, 0, 1.3f);
            WyrmArt.Light("SoulStar", Projectile.Center, Color.LightGoldenrodYellow, Projectile.rotation, .68f);
            return true;
        }
        float radius = Mode == Heavy ? 98 : 74;
        Vector2 back = Projectile.Center - Projectile.rotation.ToRotationVector2() * radius;
        WyrmStripDrawer.DrawSlash(back, radius, Projectile.rotation, .96f, soul, Projectile.velocity.X < 0);
        WyrmStripDrawer.DrawSlash(back, radius * .92f, Projectile.rotation, .82f, Color.Orange * .75f, Projectile.velocity.X < 0);
        return false;
    }
}
