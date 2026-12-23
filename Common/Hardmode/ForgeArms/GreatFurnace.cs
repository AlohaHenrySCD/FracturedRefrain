using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class GreatFurnace : ForgeWeapon
{
    public override int Index => 0;

    // Only the wielder starts a swing. Each projectile carries its own immutable heat reading.
    private int heat;
    private ulong lastSwing;
    private int Heat => Main.GameUpdateCount - lastSwing <= 100 ? heat : 0;

    public override void SetDefaults()
    {
        Configure(DamageClass.Melee, 68, 26, ModContent.ProjectileType<FurnaceEdge>(), 1f);
        Item.noUseGraphic = true;
        Item.knockBack = 6;
        Item.UseSound = SoundID.Item1;
    }

    public override bool CanUseItem(Player player) =>
        Main.myPlayer != player.whoAmI || player.altFunctionUse != 2 || Heat > 0;

    public override float UseSpeedMultiplier(Player player) => Refit == 1 ? .85f : 1f;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 aim = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        if (player.altFunctionUse == 2)
        {
            int stored = Heat;
            if (stored == 0)
                return;

            heat = 0;
            float reach = Math.Min(Vector2.Distance(position, Main.MouseWorld), 300f);
            Vector2 foot = position;
            for (float step = 8; step <= reach; step += 8)
            {
                Vector2 point = position + aim * step;
                if (Collision.SolidCollision(point - new Vector2(12), 24, 24))
                    break;
                foot = point;
            }
            float power = (1f + stored * .36f) * (Refit == 2 ? 1.25f : 1f);
            Projectile.NewProjectile(source, foot - Vector2.UnitY * 18, Vector2.Zero, ModContent.ProjectileType<MagmaVent>(),
                (int)(damage * power), knockback, player.whoAmI, stored);
            return;
        }

        heat = Math.Min(Heat + 1, Refit == 3 ? 6 : 4);
        lastSwing = Main.GameUpdateCount;
        float potency = 1f + (heat - 1) * .08f;
        if (Refit == 1)
        {
            potency *= 1.3f;
            knockback *= 1.5f;
        }
        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, (int)(damage * potency),
            knockback, player.whoAmI, aim.ToRotation(), Math.Max(1, player.itemAnimationMax), heat);
    }
}

public sealed class FurnaceEdge : ForgeShot
{
    private const int Links = 14;
    private const int Lifetime = 120;
    private const int Poses = 6;
    private const int Stride = Links + 1;
    private Vector2[] history;
    private int poses;
    private int lastTimeLeft;
    private float Progress => (Lifetime + 1 - Projectile.timeLeft) / Math.Max(1f, Projectile.ai[1]);
    private bool Soft => Projectile.ai[2] >= 4;
    private int Facing => MathF.Cos(Projectile.ai[0]) < 0 ? -1 : 1;
    private float Angle => Projectile.ai[0] + Facing * MathHelper.Lerp(-1.45f, 1.45f, Progress);

    public override void SetDefaults()
    {
        SetShot(DamageClass.Melee, 18, Lifetime, -1);
        Projectile.tileCollide = false;
        Projectile.ownerHitCheck = true;
    }

    public override void AI()
    {
        if (Projectile.owner >= Main.maxPlayers || !Main.player[Projectile.owner].active ||
            Main.player[Projectile.owner].dead || Progress > 1)
        {
            Projectile.Kill();
            return;
        }

        Player owner = Main.player[Projectile.owner];
        Projectile.Center = owner.MountedCenter;
        owner.heldProj = Projectile.whoAmI;
        if (Main.netMode != NetmodeID.Server)
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, Angle - MathHelper.PiOver2);
    }

    // Collision and the chain share the same curve. The tip follows the hilt late in the swing.
    private Vector2 Point(float t)
    {
        float length = 110;
        float angle = Angle;
        if (Soft)
        {
            length += (110 + (Projectile.ai[2] - 4) * 24) * MathF.Sin(Progress * MathHelper.Pi);
            angle -= Facing * t * t * .55f;
        }
        return Projectile.Center + angle.ToRotationVector2() * (length * t);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int segments = Soft ? Links : 1;
        Vector2 start = Projectile.Center;
        for (int i = 1; i <= segments; ++i)
        {
            Vector2 next = Point(i / (float)segments);
            float at = 0;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, next, 22, ref at))
                return true;
            start = next;
        }
        return false;
    }

    // oldPos only tracks the hand. Keep the actual blade samples, including extension and tip lag.
    private void DrawSweep()
    {
        history ??= new Vector2[Poses * Stride];
        if (lastTimeLeft != Projectile.timeLeft)
        {
            // Allow a skipped draw, but drop stale or pre-teleport poses.
            if (lastTimeLeft - Projectile.timeLeft is < 1 or > 2 ||
                Vector2.DistanceSquared(history[0], Projectile.Center) > 96 * 96)
                poses = 0;
            poses = Math.Min(poses + 1, Poses);
            Array.Copy(history, 0, history, Stride, (poses - 1) * Stride);
            lastTimeLeft = Projectile.timeLeft;
        }
        history[0] = Projectile.Center;
        for (int i = 1; i <= Links; i++)
            history[i] = Point(i / (float)Links);

        float heat = MathHelper.Clamp(Projectile.ai[2] / 6f, 0f, 1f);
        Color hot = Color.Lerp(ForgeColors.Iron, ForgeColors.Gold, heat);
        for (int age = poses - 1; age > 0; age--)
        {
            int row = Stride * age;
            float fresh = 1f - age / (float)Poses;
            Color tint = Color.Lerp(ForgeColors.Air, hot, fresh * fresh);
            WeaponLight.Glow(history[row + Links] - Vector2.UnitY * age * 1.4f, 34 + age * 6,
                tint, .14f * fresh);
            // The tip keeps the longest arc. Trace the outer blade of two fading poses.
            for (int i = Links; i >= 6 + age; i -= 2)
            {
                float weight = fresh * i / Links;
                WeaponLight.Streak(history[row + i], history[row + i - Stride],
                    5f + weight * (12 + 9 * heat), tint, (.32f + .25f * heat) * weight);
            }
            if (age == 2 || age == 4)
            {
                for (int i = 6; i <= Links; i++)
                    WeaponLight.Beam(history[row + i - 1], history[row + i], 12f,
                        tint, .34f * fresh * i / Links);
            }
        }

        for (int i = 4; i <= Links; i++)
        {
            float t = i / (float)Links;
            WeaponLight.Beam(history[i - 1], history[i], 18 + 14 * t,
                Color.Lerp(ForgeColors.Iron, hot, t), (.24f + .25f * heat) * t);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        DrawSweep();
        if (!Soft)
        {
            Texture2D blade = TextureAssets.Projectile[Type].Value;
            Main.EntitySpriteDraw(blade, Projectile.Center - Main.screenPosition, null,
                Color.Lerp(Color.White, Color.OrangeRed, Projectile.ai[2] * .22f),
                Angle + MathHelper.PiOver4, new Vector2(0, blade.Height), 110f / blade.Size().Length(), SpriteEffects.None);
            return false;
        }
        Texture2D link = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/ForgeArms/FurnaceLink",
            AssetRequestMode.ImmediateLoad).Value;
        Vector2 start = Projectile.Center;
        for (int i = 1; i <= Links; i++)
        {
            Vector2 point = history[i];
            Vector2 segment = point - start;
            Vector2 scale = new((segment.Length() + 2) / link.Width, 1f);
            Main.EntitySpriteDraw(link, (start + point) * .5f - Main.screenPosition, null, Color.White,
                segment.ToRotation(), link.Size() * .5f, scale, SpriteEffects.None);
            start = point;
        }
        return false;
    }

    public override void PostDraw(Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || poses == 0 || lastTimeLeft != Projectile.timeLeft)
            return;
        float flash = Math.Max(0f, 1f - Math.Abs(Progress - .5f) * 6f);
        Vector2 tip = history[Links];
        WeaponLight.Glow(tip, Soft ? 48 : 34, ForgeColors.Iron, .31f + flash * .18f);
        WeaponLight.Star(tip, 14 + Projectile.ai[2] * 2 + flash * 21, ForgeColors.Gold,
            .38f + flash * .43f, (tip - history[Links - 1]).ToRotation());
    }
}

public sealed class MagmaVent : ForgeShot
{
    public override void SetDefaults()
    {
        SetShot(DamageClass.Melee, 36, 24, -1);
        Projectile.tileCollide = false;
    }

    public override void AI()
    {
        Vector2 foot = Projectile.Bottom;
        int stages = Math.Min(25 - Projectile.timeLeft, 3 + (int)Projectile.ai[0] * 2);
        int height = 16;
        while (height < stages * 16 && !Collision.SolidCollision(foot - new Vector2(18, height + 16), 36, 16))
            height += 16;
        Projectile.height = height;
        Projectile.Bottom = foot;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D flame = TextureAssets.Projectile[Type].Value;
        Vector2 foot = Projectile.Bottom;
        float lift = (24 - Projectile.timeLeft) / 24f;
        float heat = Projectile.ai[0] / 6f;
        WeaponLight.Glow(Projectile.Center, 50 + 35 * heat, ForgeColors.Iron, .31f);
        WeaponLight.Ring(foot, 32 + 86 * lift, ForgeColors.Gold, .56f * (1 - lift), .24f);
        Vector2 scale = new(Projectile.width / (float)flame.Width, Projectile.height / (float)flame.Height);
        Main.EntitySpriteDraw(flame, Projectile.Bottom - Main.screenPosition, null, Color.White, 0,
            new Vector2(flame.Width * .5f, flame.Height), scale, SpriteEffects.None);
        // The real column can stop at a low ceiling. Keep the rising iron inside its height.
        for (int i = 0; i < 5; ++i)
        {
            float rise = (lift * (1.25f + i * .19f) + i * .37f) % 1f;
            Vector2 start = foot + Vector2.UnitX * ((i - 2) * 6f);
            Vector2 head = start - Vector2.UnitY * (rise * Projectile.height);
            Vector2 tail = start - Vector2.UnitY * (Math.Max(0f, rise - .29f) * Projectile.height);
            WeaponLight.Streak(tail, head, 9f, i % 2 == 0 ? ForgeColors.Gold : ForgeColors.Air,
                MathF.Sin(rise * MathHelper.Pi) * (.33f + heat * .23f));
        }
        WeaponLight.Star(Projectile.Top, 24 + heat * 14, ForgeColors.Gold, .65f * (1 - lift));
        return false;
    }
}
