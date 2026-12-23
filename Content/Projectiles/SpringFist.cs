using System;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class SpringFist : ModProjectile
{
    public override string LocalizationCategory => "SpringGlove.Projectiles";

    private const int Size = 22;
    private static Asset<Texture2D> coil;

    public override void Unload() => coil = null;

    private Vector2 hand, sweepStart;
    private Vector2 impact;
    private int impactTick;
    private bool starImpact;
    private int Duration => (int)Projectile.ai[0];
    private int Tick => (int)Projectile.ai[1];
    private int Peak => (Duration + 1) / 2;
    private int NormalEnd => Math.Min((Duration + 1) / 3, Peak - 1);
    private bool Star => Tick > NormalEnd && Tick <= Peak && Vector2.DistanceSquared(hand, Projectile.Center) > 96 * 96;
    private Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private Player Owner => Main.player[Projectile.owner];
    private bool Holding => (uint)Projectile.owner < Main.maxPlayers && Owner.active && !Owner.dead &&
        !Owner.ghost && !Owner.CCed && !Owner.noItems && Owner.HeldItem.ModItem is SpringGlove;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 2;
        ProjectileID.Sets.NoMeleeSpeedVelocityScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = Size;
        Projectile.aiStyle = -1;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanCutTiles() => false;
    public override bool? CanDamage() => Tick > 0 && Tick <= Peak && Holding ? null : false;

    // Round the phase boundaries, not the sampled reach, so even odd durations reach both landmarks.
    private float Reach(int tick)
    {
        if (tick <= 0)
            return 0f;
        if (tick <= NormalEnd)
            return 96f * tick / NormalEnd;
        if (tick <= Peak)
            return 96f + 32f * (tick - NormalEnd) / (Peak - NormalEnd);
        return Math.Max(12f, 128f - 116f * (tick - Peak) / Math.Max(1, Duration - Duration / 6 - Peak));
    }

    private static Rectangle FistAt(Vector2 center) =>
        new((int)center.X - Size / 2, (int)center.Y - Size / 2, Size, Size);

    // Test the entire glove, including the two corners swept by a diagonal pixel step.
    private static Vector2 StopAtWall(Vector2 from, Vector2 to, bool fromHand = false)
    {
        Rectangle bounds = Rectangle.Union(FistAt(from), FistAt(to));
        if (!Collision.SolidCollision(bounds.TopLeft(), bounds.Width, bounds.Height))
            return to;

        Vector2 last = from;
        // A 22 px glove can overlap the wall behind a 20 px player by one pixel.
        // Clear only that trailing pixel, without skipping any vertical travel on steep shots.
        if (fromHand && Collision.SolidCollision(FistAt(from).TopLeft(), Size, Size))
        {
            if (Math.Abs(to.X - from.X) < 1f)
                return from;
            last.X += to.X > from.X ? 1f : -1f;
            if (Collision.SolidCollision(FistAt(last).TopLeft(), Size, Size))
                return from;
        }
        float minX = Math.Min(last.X, to.X), maxX = Math.Max(last.X, to.X);
        int steps = (int)MathF.Ceiling(Vector2.Distance(from, to));
        for (int i = 1; i <= steps; i++)
        {
            Vector2 next = Vector2.Lerp(from, to, i / (float)steps);
            next.X = Math.Clamp(next.X, minX, maxX);
            Rectangle area = Rectangle.Union(FistAt(last), FistAt(next));
            if (Collision.SolidCollision(area.TopLeft(), area.Width, area.Height))
                break;
            last = next;
        }
        return last;
    }

    public override void AI()
    {
        if (!Holding || Duration <= 0 || Tick < 0 || Tick >= Duration)
        {
            Projectile.Kill();
            return;
        }

        Projectile.ai[1]++;
        Projectile.timeLeft = Duration - Tick + 1;
        Vector2 oldHand = hand;
        hand = Owner.MountedCenter;
        Vector2 aim = Aim;
        Vector2 end = StopAtWall(hand, hand + aim * Reach(Tick), fromHand: true);
        if (Tick <= Peak)
        {
            // Ignore old world positions on teleports, late sync or a sudden change in obstruction.
            Vector2 start = hand + aim * Math.Min(Reach(Tick - 1), Vector2.Distance(hand, end));
            if (Tick > 1 && Vector2.DistanceSquared(oldHand, hand) <= 24 * 24 &&
                Vector2.DistanceSquared(start, Projectile.Center) <= 24 * 24)
                start = Projectile.Center;
            sweepStart = StopAtWall(end, start);
        }
        Projectile.Center = end;
        if (Main.netMode != NetmodeID.Server)
        {
            Owner.heldProj = Projectile.whoAmI;
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, aim.ToRotation() - MathHelper.PiOver2);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        // Rehearsal checks this directly, before the next projectile update, even on the server.
        // CanHitLine can reject upward shots along a wall behind the hand. Use it only at contact,
        // after the full glove sweep and the owner's line-of-sight check.
        if (CanDamage() == false || Projectile.Center == hand || Vector2.DistanceSquared(hand, Owner.MountedCenter) > 24 * 24 ||
            !Rectangle.Union(projHitbox, FistAt(sweepStart)).Intersects(targetHitbox) ||
            !Collision.CanHit(Owner.MountedCenter, 1, 1, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height))
            return false;

        int steps = (int)MathF.Ceiling(Vector2.Distance(sweepStart, Projectile.Center));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = Vector2.Lerp(Projectile.Center, sweepStart, i / (float)Math.Max(1, steps));
            if (FistAt(point).Intersects(targetHitbox) &&
                Collision.CanHitLine(point, 1, 1, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height))
                return true;
        }
        return false;
    }

    public override bool? CanHitNPC(NPC target)
    {
        if (Projectile.owner != Main.myPlayer ||
            (uint)target.realLife < Main.maxNPCs && Projectile.localNPCImmunity[target.realLife] != 0)
            return false;
        return null;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Star)
        {
            modifiers.SourceDamage *= 1.5f;
            modifiers.Knockback *= 1.75f;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if ((uint)target.realLife < Main.maxNPCs)
            Projectile.localNPCImmunity[target.realLife] = -1;

        // One spray even on a crowd. A later long-range hit may replace a regular hit.
        if (Main.netMode != NetmodeID.Server && (impactTick == 0 || Star && !starImpact))
        {
            impactTick = Tick;
            starImpact = Star;
            impact = Vector2.Clamp(Projectile.Center + Aim * (Size / 2f), target.position, target.position + target.Size);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Tick <= 0 || !Holding)
            return false;

        Vector2 aim = Aim;
        float angle = aim.ToRotation();
        SpriteEffects flip = aim.X < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 start = hand + aim * 10f;
        float extension = Vector2.Dot(Projectile.Center - start, aim) - 10f;
        if (extension > 0f)
        {
            Texture2D turn = (coil ??= ModContent.Request<Texture2D>(Texture + "_Coil")).Value;
            const int turns = 8;
            float pitch = extension / turns;
            Vector2 scale = new((pitch + 0.5f) / turn.Width, 0.72f - 0.14f * extension / 108f);
            for (int i = 0; i < turns; i++)
                Main.EntitySpriteDraw(turn, start + aim * (pitch * i) - Main.screenPosition, null,
                    lightColor, angle, new Vector2(0, turn.Height / 2f), scale, flip);
        }

        // Keep the front seam at the 11 px contact radius. Only the harmless return can rock.
        if (Tick > Peak && Duration > Peak)
            angle += Owner.direction * 0.17f * MathF.Sin(MathHelper.TwoPi * (Tick - Peak) / (Duration - Peak));
        Texture2D glove = TextureAssets.Projectile[Type].Value;
        bool star = Star;
        Rectangle frame = glove.Frame(1, 2, 0, star ? 1 : 0);
        Main.EntitySpriteDraw(glove, Projectile.Center - Main.screenPosition, frame,
            star ? Color.Lerp(lightColor, Color.White, 0.6f) : lightColor, angle,
            new Vector2(21, 17), 11f / 17f, flip);

        if (star && ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D glint))
            Main.EntitySpriteDraw(glint, Projectile.Center - Main.screenPosition, null, new Color(225, 207, 139, 0),
                angle, glint.Size() / 2, 38f / glint.Width, SpriteEffects.None);

        int age = Tick - impactTick;
        if (impactTick > 0 && age is >= 0 and < 5 &&
            ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D spark))
        {
            Color tint = starImpact ? new Color(255, 228, 126, 0) : new Color(235, 132, 79, 0);
            Vector2 size = new((starImpact ? 21f : 13f) / spark.Width, 9f / spark.Height);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 ray = aim.RotatedBy(i * 1.08f);
                Main.EntitySpriteDraw(spark, impact - Main.screenPosition + ray * (6 + age * 3), null,
                    tint * (1f - age / 5f), ray.ToRotation(), spark.Size() * new Vector2(0.87f, 0.5f),
                    size, SpriteEffects.None);
            }
        }
        return false;
    }
}
