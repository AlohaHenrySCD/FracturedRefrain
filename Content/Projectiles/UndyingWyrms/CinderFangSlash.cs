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
            Home(36, .45f, 1200);
        else if (++Projectile.localAI[0] > 3)
            Home(30, .105f, 720);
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
        Vector2 back = Projectile.Center - Projectile.velocity * 1.8f;
        WyrmArt.Line(Main.spriteBatch, back, Projectile.Center, soul * .7f, 6);
        if (Mode != Fang)
            WyrmArt.Arc(Main.spriteBatch, back, 54, soul, Mode == Heavy ? 13 : 8,
                Projectile.rotation - .84f, 1.68f);
        return true;
    }
}
