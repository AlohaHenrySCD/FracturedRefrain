using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingMiniWyrmSpear : WyrmPlayerShot
{
    internal const int Sparks = 1, Nova = 2;
    private int Mode => (int)Projectile.ai[0];
    internal override bool Derived => Mode != 0;
    internal override int MarkSoul => Mode == Nova ? (int)Projectile.ai[1] : Mode == Sparks ? 0 : 1;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 7;
        ProjectileID.Sets.TrailingMode[Type] = 0;
        ProjectileID.Sets.MinionShot[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 480;
    }

    public override void SetDefaults()
    {
        Defaults(26, 76, DamageClass.Summon, -1);
        Projectile.penetrate = 2;
    }

    public override void AI()
    {
        if (Mode != 0)
        {
            if (Projectile.localAI[0]++ == 0)
            {
                Projectile.timeLeft = 14;
                Projectile.penetrate = -1;
                if (Main.netMode != NetmodeID.Server)
                {
                    WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(MarkSoul), Mode == Nova ? 34 : 8);
                    if (Mode == Nova)
                        SoundEngine.PlaySound(SoundID.Item74, Projectile.Center);
                }
            }
            return;
        }
        Home(28, .09f, 680, (int)Projectile.ai[1]);
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Glow(1);
    }

    public override bool? CanHitNPC(NPC target) =>
        Mode == Sparks && UndyingTriadMarkNPC.Body(target).whoAmI == Projectile.ai[1] ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Mode == 0 ? null : Projectile.timeLeft >= 12 &&
            WyrmArt.Band(targetHitbox, Projectile.Center, 0, Mode == Nova ? 820 : 144);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Mode == 0)
        {
            WyrmStripDrawer.DrawTrail(Projectile, WyrmArt.Soul(1), 28);
            var tex = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White,
                Projectile.rotation, tex.Size() * .5f, 1.22f, Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
            return false;
        }
        float fade = Projectile.timeLeft / 14f;
        Color soul = WyrmArt.Soul(MarkSoul);
        WyrmStripDrawer.DrawRing(Projectile.Center, (1 - fade * fade) * (Mode == Nova ? 410 : 72),
            (Mode == Nova ? 24 : 8) * fade, soul * fade);
        if (Mode == Nova)
            WyrmArt.Core(Projectile.Center, soul, fade * 6, fade * 2);
        return false;
    }
}
