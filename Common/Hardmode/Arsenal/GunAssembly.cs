using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

// The non-damaging gun parts double as the equipped mode. No inventory or save state.
public sealed class GunAssembly : ArsenalShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Arsenal/ReverseEngineering";
    public override void SetDefaults() => Setup(DamageClass.Ranged, 16, 60);
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (!Owner.active || Owner.dead || Mine && Owner.HeldItem.ModItem is not ReverseEngineering)
        {
            Projectile.Kill();
            return;
        }
        if (Owner.HeldItem.ModItem is ReverseEngineering) Projectile.timeLeft = 60;
        Projectile.Center = Owner.MountedCenter;
        Projectile.ai[1] = Math.Min(Projectile.ai[1] + 1, 12);
        if (Projectile.ai[2] > 0) Projectile.ai[2]--;
    }

    internal static Vector2 Barrel(Player player, Vector2 axis, int side, float age)
    {
        Vector2 center = player.MountedCenter;
        Vector2 normal = new(-axis.Y, axis.X);
        float slide = MathHelper.SmoothStep(0, 1, Math.Clamp(age / 9f, 0, 1));
        Vector2 point = center + axis * (19 - 26 * slide) + normal * side * (6 + 33 * slide);
        return Collision.CanHitLine(center, 1, 1, point, 1, 1) ? point : center;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var texture = TextureAssets.Projectile[Type].Value;
        Vector2 axis = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 normal = new(-axis.Y, axis.X);
        bool rail = Projectile.ai[0] == 1;
        float age = Projectile.ai[1];
        float kick = Projectile.ai[2] / 6f;
        float lift = MathF.Sin(MathHelper.Pi * age / 12);
        Color tint = rail ? Color.DeepSkyBlue : Color.Orange;
        // Two cropped steel rails slide off the body. In drone mode each keeps a breech.
        Rectangle section = rail ? new Rectangle(24, 4, 24, 7) : new Rectangle(12, 3, 36, 12);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 muzzle = rail ? Projectile.Center + axis * 41 + normal * side * (7 + 13 * lift)
                : Barrel(Owner, axis, side, age);
            if (!rail && muzzle == Owner.MountedCenter) continue;
            Vector2 rear = muzzle - axis * section.Width;
            if (!rail) Beam(Projectile.Center, rear, 8, Color.SkyBlue, .2f);
            Glow(rear, 32, tint, .18f + lift * .2f);
            Main.EntitySpriteDraw(texture, muzzle - axis * (kick * 4) - Main.screenPosition, section, Color.White,
                axis.ToRotation(), new Vector2(section.Width, section.Height * .5f), 1,
                side > 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);
            Streak(rear, muzzle, 7, tint, .23f + lift * .34f);
            Star(muzzle, 15 + 20 * kick, tint, .21f + .45f * kick, axis.ToRotation());
        }
        return false;
    }
}

public sealed class RailSlug : ArsenalShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Arsenal/Rivet";
    private bool Rail => Projectile.ai[0] == 1;

    public override void SetDefaults() => Setup(DamageClass.Ranged, 16, 64, tiles: true);

    public override void AI()
    {
        if (Projectile.timeLeft == 64)
        {
            Projectile.extraUpdates = Rail ? 2 : 0;
            Projectile.ArmorPenetration = Rail ? 36 : 12;
            if (!Rail) Projectile.penetrate = 1;
            if (Rail && Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item91 with { Volume = .41f }, Projectile.Center);
        }
        if (!Rail && Mine && Projectile.timeLeft % 4 == 0 &&
            ArsenalWeapon.Nearest(Projectile.Center, 168) is NPC target)
        {
            Vector2 velocity = Projectile.velocity;
            Vector2 aim = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
            if (Vector2.Dot(velocity, aim) > 0)
            {
                Projectile.velocity = Vector2.Lerp(velocity, aim * velocity.Length(), .35f);
                Projectile.netUpdate = true;
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (projHitbox.Intersects(targetHitbox)) return true;
        float dist = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - Projectile.velocity, Projectile.Center, Rail ? 14 : 8, ref dist);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 tip = Projectile.Center;
        Color tint = Rail ? Color.Cyan : Color.Orange;
        Streak(tip - Projectile.velocity * (Rail ? 6 : 2), tip, Rail ? 21 : 10, tint, .58f);
        if (Rail) AttackCues.Current(tip - Projectile.velocity * 4, tip, Projectile.timeLeft);
        Glow(tip, Rail ? 38 : 21, tint, .35f);
        return DrawCentered(Color.White);
    }
}
