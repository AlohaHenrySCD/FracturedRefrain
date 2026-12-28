using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class OverclockedGreatFurnace : GreatFurnace
{
    protected override int StockType => ModContent.ItemType<GreatFurnace>();
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 198;
        Item.rare = ItemRarityID.Lime;
    }
}

public class GreatFurnace : ForgeWeapon
{
    public override int Index => 0;

    // Only the wielder starts a swing. Hit changes are mirrored to peers through the swing projectile.
    private int heat;
    private ulong lastSwing;
    private bool backswing;

    internal int HitHeat()
    {
        heat = Math.Min(Heat + 1, Refit == 3 ? 6 : 4);
        lastSwing = Main.GameUpdateCount;
        return heat;
    }

    private int Heat => Main.GameUpdateCount - lastSwing <= 100 ? heat : 0;

    public override void SetDefaults()
    {
        Configure(DamageClass.Melee, 112, 26, ModContent.ProjectileType<FurnaceEdge>(), 1f);
        Item.noUseGraphic = true;
        Item.knockBack = 6;
        Item.UseSound = SoundID.Item1;
    }

    public override bool CanUseItem(Player player) =>
        Main.myPlayer != player.whoAmI || player.altFunctionUse != 2 || Heat > 0;

    public override float UseSpeedMultiplier(Player player) => Refit == 1 ? .85f : 1f;

    // Set the lip on the first solid surface. Never search through a ceiling or a wall.
    private static Vector2 Settle(Vector2 foot, int depth)
    {
        for (int dy = 0; dy <= depth; dy += 2)
        {
            Vector2 next = foot + Vector2.UnitY * dy;
            if (Collision.SolidCollision(next - new Vector2(18, 0), 36, 2))
                return next;
        }
        return foot;
    }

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
            backswing = false;
            bool rupture = Overclocked && stored >= 4;
            int impact = Math.Clamp(player.itemAnimationMax / 3, 1, 8);
            Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, 0, 0,
                player.whoAmI, aim.ToRotation(), Math.Max(1, player.itemAnimationMax), 0);
            foot = Settle(foot, rupture ? 112 : 24);
            bool grounded = Collision.SolidCollision(foot - new Vector2(18, 0), 36, 2);
            float stride = aim.X < 0 ? -56 : 56;
            for (int i = 0; i < (rupture ? 5 : 1); i++)
            {
                if (i > 0)
                {
                    Vector2 next = foot + Vector2.UnitX * stride;
                    if (!Collision.CanHitLine(foot - Vector2.UnitY * 10, 1, 1, next - Vector2.UnitY * 10, 1, 1) ||
                        Collision.SolidCollision(next - new Vector2(18, 16), 36, 16))
                        break;
                    foot = Settle(next, 32);
                    bool landed = Collision.SolidCollision(foot - new Vector2(18, 0), 36, 2);
                    if (grounded && !landed) break;
                    grounded = landed;
                }
                // Split the old three-column damage budget across a longer fault.
                Projectile.NewProjectile(source, foot - Vector2.UnitY * 18, Vector2.Zero,
                    ModContent.ProjectileType<MagmaVent>(), (int)(damage * power * (i == 0 ? 1f : .5f)),
                    knockback, player.whoAmI, stored, impact + i * 5, Overclocked ? 1 : 0);
            }
            return;
        }

        if (Heat == 0) backswing = false;
        HitHeat();
        float potency = 1f + (heat - 1) * .08f;
        if (Refit == 1)
        {
            potency *= 1.3f;
            knockback *= 1.5f;
        }
        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type, (int)(damage * potency),
            knockback, player.whoAmI, aim.ToRotation(), Math.Max(1, player.itemAnimationMax) * (backswing ? -1 : 1),
            Overclocked ? -heat : heat);
        backswing = !backswing;
    }
}

public sealed class FurnaceEdge : ForgeShot
{
    private static Asset<Texture2D> links;
    private GreatFurnace sourceWeapon;
    private bool released;

    public override void Load()
    {
        if (!Main.dedServ)
            links = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/ForgeArms/FurnaceLink");
    }

    public override void Unload() => links = null;

    public override void OnSpawn(IEntitySource source)
    {
        if (source is EntitySource_ItemUse use)
            sourceWeapon = use.Item.ModItem as GreatFurnace;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || sourceWeapon == null || target.friendly || target.CountsAsACritter)
            return;
        int next = Math.Sign(Projectile.ai[2]) * sourceWeapon.HitHeat();
        if (Projectile.ai[2] == next) return;
        Projectile.ai[2] = next;
        Projectile.netUpdate = true;
    }

    private const int Links = 14;
    private const int Lifetime = 120;
    private const int Poses = 6;
    private const int Stride = Links + 1;
    private Vector2[] history;
    private int poses;
    private int lastTimeLeft;
    private float Progress => (Lifetime + 1 - Projectile.timeLeft) / Math.Max(1f, Math.Abs(Projectile.ai[1]));
    private bool Soft => Math.Abs(Projectile.ai[2]) >= 4;
    private int Facing => MathF.Cos(Projectile.ai[0]) < 0 ? -1 : 1;
    private bool Slam => Projectile.ai[2] == 0;
    private int Swing => Projectile.ai[1] < 0 ? -Facing : Facing;
    private float Angle => Slam
        ? Facing * MathHelper.Lerp(-1.42f, .94f, Math.Min(1, Progress * 3)) + (Facing < 0 ? MathHelper.Pi : 0)
        : Projectile.ai[0] + Swing * (MathHelper.SmoothStep(-1.52f, 1.52f, Progress)
            + (Soft ? .42f * MathF.Sin(Progress * MathHelper.Pi) : 0));

    public override bool? CanDamage() => Slam ? false : null;

    public override void SetDefaults()
    {
        SetShot(DamageClass.Melee, 18, Lifetime, -1);
        Projectile.tileCollide = false;
        Projectile.ownerHitCheck = true;
    }

    public override void AI()
    {
        if (Projectile.owner >= Main.maxPlayers || !Main.player[Projectile.owner].active ||
            Main.player[Projectile.owner].dead || Main.player[Projectile.owner].CCed ||
            Main.player[Projectile.owner].HeldItem.ModItem is not GreatFurnace || Progress > 1)
        {
            Projectile.Kill();
            return;
        }

        Player owner = Main.player[Projectile.owner];
        Projectile.Center = owner.MountedCenter;
        if (!released && Progress >= .5f && Projectile.ai[2] >= 4)
        {
            released = true;
            // Start at the hand so a short wall between the wielder and whip tip still blocks the cast.
            if (Mine)
            {
                Vector2 forward = Projectile.ai[0].ToRotationVector2();
                Vector2 cursor = (Main.MouseWorld - Projectile.Center).SafeNormalize(forward);
                float correction = MathHelper.WrapAngle(cursor.ToRotation() - Projectile.ai[0]);
                Vector2 launch = forward.RotatedBy(Math.Clamp(correction, -.35f, .35f));
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                    launch * 14, ModContent.ProjectileType<TemperBlade>(),
                    Math.Max(1, (int)(Projectile.damage * .53f)), 2, Projectile.owner);
            }
        }
        if (!released && FoundryRules.ReleaseWave(Progress, Projectile.ai[2]))
        {
            released = true;
            Vector2 aim = Projectile.ai[0].ToRotationVector2();
            if (Mine)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + aim * 96, aim * 14,
                    ModContent.ProjectileType<ForgeWave>(), (int)(Projectile.damage * .8f), 3, Projectile.owner);
                for (int side = -1; side <= 1; side += 2)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center + aim * 96,
                        aim.RotatedBy(side * .24f) * 12, ModContent.ProjectileType<ForgeWave>(),
                        Math.Max(1, Projectile.damage / 5), 1, Projectile.owner, -1);
            }
        }
        owner.heldProj = Projectile.whoAmI;
        if (Main.netMode != NetmodeID.Server)
        {
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, Angle - MathHelper.PiOver2);
            if (Soft && Progress >= .46f && Projectile.localAI[0] == 0)
            {
                Projectile.localAI[0] = 1;
                SoundEngine.PlaySound(SoundID.Item153 with { Volume = .45f }, Point(1));
            }
        }
    }

    // Collision and the chain share the same curve. The tip follows the hilt late in the swing.
    private Vector2 Point(float t)
    {
        float length = 110;
        float angle = Angle;
        if (Soft)
        {
            length += (110 + (Math.Abs(Projectile.ai[2]) - 4) * 24) * MathF.Sin(Progress * MathHelper.Pi);
            // A travelling bend straightens as the tip crosses the aim line.
            float bend = .42f + .34f * MathF.Sin((Progress - .5f) * MathHelper.TwoPi + (1 - t) * 3);
            angle -= Swing * t * t * bend;
        }
        return Projectile.Center + angle.ToRotationVector2() * (length * t);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Projectile.WithinRange(targetHitbox.ClosestPointInRect(Projectile.Center), Soft ? 292 : 134))
            return false;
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

        float heat = MathHelper.Clamp(Math.Abs(Projectile.ai[2]) / 6f, 0f, 1f);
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
                Color.Lerp(Color.White, Color.OrangeRed, Math.Abs(Projectile.ai[2]) * .22f),
                Angle + MathHelper.PiOver4, new Vector2(0, blade.Height), 110f / blade.Size().Length(), SpriteEffects.None);
            return false;
        }
        Texture2D link = links.Value;
        Vector2 start = Projectile.Center;
        for (int i = 1; i <= Links; i++)
        {
            Vector2 point = history[i];
            Vector2 segment = point - start;
            float surge = .5f + .5f * MathF.Cos((i / (float)Links - Progress * 2) * MathHelper.TwoPi);
            Vector2 scale = new((segment.Length() + 3) / link.Width, 1.2f - i * .045f + .18f * surge);
            Main.EntitySpriteDraw(link, (start + point) * .5f - Main.screenPosition, null,
                Color.Lerp(Color.OrangeRed, Color.LightGoldenrodYellow, surge) * .82f,
                segment.ToRotation(), link.Size() * .5f, scale, SpriteEffects.None);
            WeaponLight.Streak(start - segment * .55f, point + segment * .55f, 17 + 7 * surge,
                ForgeColors.Gold, .45f + .38f * surge);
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
        WeaponLight.Star(tip, 14 + Math.Abs(Projectile.ai[2]) * 2 + flash * 21, ForgeColors.Gold,
            .38f + flash * .43f, (tip - history[Links - 1]).ToRotation());
    }
}

public sealed class TemperBlade : ForgeShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/ForgeArms/FurnaceLink";
    private const int Turn = 38;
    private const int Life = 90;
    private bool Returning => Projectile.ai[0] > Turn;

    public override void SetDefaults()
    {
        SetShot(DamageClass.Melee, 54, Life, -1);
        Projectile.extraUpdates = 2;
    }

    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        width = height = 12;
        return true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        projHitbox.Intersects(targetHitbox) &&
        Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);

    public override void AI()
    {
        if (Projectile.owner >= Main.maxPlayers || !Main.player[Projectile.owner].active || Main.player[Projectile.owner].dead)
        {
            Projectile.Kill();
            return;
        }
        Projectile.ai[0]++;
        if (Returning)
        {
            if (Projectile.ai[0] == Turn + 1)
            {
                Array.Clear(Projectile.localNPCImmunity);
                if (Mine) Projectile.netUpdate = true;
            }
            Vector2 toHand = Main.player[Projectile.owner].MountedCenter - Projectile.Center;
            if (toHand.LengthSquared() <= 16 * 16)
            {
                Projectile.Kill();
                return;
            }
            Projectile.velocity = toHand.SafeNormalize(Vector2.UnitX) * 16;
        }
        Projectile.rotation += .18f * Math.Sign(Projectile.velocity.X == 0 ? 1 : Projectile.velocity.X);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var link = TextureAssets.Projectile[Type].Value;
        Vector2 center = Projectile.Center;
        float fade = Math.Min(1, Math.Min(Projectile.ai[0], Life - Projectile.ai[0]) / 6f);
        float flare = Math.Max(0, 1 - Math.Abs(Projectile.ai[0] - Turn) / 6f);
        Color edge = Returning ? ForgeColors.Air : ForgeColors.Iron;
        WeaponLight.Streak(center - Projectile.velocity * 4, center, 30, edge, .52f * fade);
        for (int i = -3; i <= 3; i++)
        {
            float angle = Projectile.rotation + i * .42f;
            Vector2 radial = angle.ToRotationVector2();
            Vector2 tip = center + radial * 22;
            WeaponLight.Streak(tip - Projectile.velocity * (2 + i * .35f), tip, 12, edge, .53f * fade);
            Main.EntitySpriteDraw(link, tip - Main.screenPosition, null,
                (Returning ? Color.LightCyan : Color.Wheat) * fade, angle + MathHelper.PiOver2,
                link.Size() * .5f, 11f / link.Width, SpriteEffects.None);
        }
        WeaponLight.Star(center, 23 + flare * 36, ForgeColors.Gold, (.48f + flare * .4f) * fade, Projectile.rotation);
        return false;
    }
}

public sealed class MagmaVent : ForgeShot
{
    private bool Erupting => Projectile.localAI[0] > 0;
    public override bool? CanDamage() => Erupting ? null : false;

    public override void SetDefaults()
    {
        SetShot(DamageClass.Melee, 36, 24, -1);
        Projectile.tileCollide = false;
    }

    public override void AI()
    {
        if (Projectile.ai[1] > 0)
        {
            Projectile.ai[1]--;
            Projectile.timeLeft++;
            return;
        }
        Projectile.localAI[0] = 1;
        if (Main.netMode != NetmodeID.Server && Projectile.timeLeft == 24)
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = .34f, Pitch = .22f }, Projectile.Bottom);
        if (Mine && Projectile.ai[2] > 0 && Projectile.timeLeft == 1)
            ForgeBurst.Spawn(Projectile, Projectile.Bottom, true);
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
        if (!Erupting)
        {
            float hot = Math.Clamp(1 - Projectile.ai[1] / 12f, 0, 1);
            Vector2 lip = Projectile.Bottom;
            WeaponLight.Beam(lip - Vector2.UnitX * 32, lip + Vector2.UnitX * 32, 12, ForgeColors.Iron, hot);
            WeaponLight.Glow(lip, 38, ForgeColors.Gold, hot * .55f);
            return false;
        }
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
