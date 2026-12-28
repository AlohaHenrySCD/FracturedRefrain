using System;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public partial class SeventhPressSwing : ModProjectile
{
    private const int Full = 14, Impact = 8, Lift = 10, Apex = 15;
    private const float Scale = .95f, Offset = 320f;
    private const int ShaftStart = 64, ShaftEnd = 164, BaseExtension = 184, MaxDrop = 160;
    private Player Owner => Main.player[Projectile.owner];
    // The synced projectile type fixes the model for the entire stroke, even during a swap.
    private bool Prototype => this is TrialHalberdSwing;
    private bool MatchingWeapon => Owner.HeldItem.type == (Prototype
        ? ModContent.ItemType<TrialHalberd>() : ModContent.ItemType<SeventhPress>());
    // ai[0] is facing, ai[1] is pressure, ai[2] counts from release (zero while holding).
    private int Facing => Projectile.ai[0] < 0 ? -1 : 1;
    private int Pressure => (int)Projectile.ai[1];
    private int Frame => (int)Projectile.ai[2];
    private bool Heavy => Pressure >= Full;
    private bool Lifting => Prototype && Heavy && Frame is >= Lift and <= Apex;
    private float Gravity => Owner.gravDir;
    private Vector2 landing;
    private bool clear;

    public override string LocalizationCategory => "SeventhPress.Projectiles";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 520;
        ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.friendly = Projectile.hide = Projectile.netImportant = true;
        Projectile.ownerHitCheck = Projectile.ignoreWater = true;
        Projectile.ownerHitCheckDistance = 512f;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanCutTiles() => false;
    public override bool? CanDamage() => (Frame is >= 2 and <= Impact || Lifting) && MatchingWeapon ? null : false;

    private bool InputBlocked() => !Main.hasFocus || Owner.mouseInterface || Main.blockMouse ||
        !Main.mouseItem.IsAir || Main.mapFullscreen || Main.gameMenu || Main.ingameOptionsWindow ||
        PlayerInput.WritingText || Main.drawingPlayerChat || Owner.talkNPC >= 0 || Owner.chest != -1;

    public override void AI()
    {
        bool mine = Projectile.owner == Main.myPlayer;
        if ((uint)Projectile.owner >= Main.maxPlayers || !Owner.active || Owner.dead ||
            (mine && (!MatchingWeapon || Owner.noItems || Owner.CCed ||
                Owner.isOperatingAnotherEntity || (Frame == 0 && InputBlocked()))))
        {
            Projectile.Kill();
            return;
        }
        if (!MatchingWeapon)
            return; // Equipment and projectile packets may arrive out of order.

        if (Frame > 0)
            Projectile.ai[2]++;
        else
        {
            if (mine && !Heavy)
            {
                float dx = Main.MouseWorld.X - Owner.MountedCenter.X;
                if (Math.Abs(dx) > 3 && Math.Sign(dx) != Facing)
                {
                    Projectile.ai[0] = Math.Sign(dx);
                    Projectile.netUpdate = true;
                }
            }
            if (mine && !PlayerInput.Triggers.Current.MouseLeft)
            {
                Projectile.ai[2] = 1;
                Projectile.netUpdate = true;
            }
            else if (!Heavy)
            {
                Projectile.ai[1]++;
                if (mine && Pressure is Full / 2 or Full)
                    Projectile.netUpdate = true;
            }
        }

        if (Frame >= (Heavy ? 18 : 14))
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 60;
        Owner.ChangeDir(Facing);
        Owner.heldProj = Projectile.whoAmI;
        Owner.SetDummyItemTime(2);
        Projectile.Center = Owner.MountedCenter;
        if (Heavy)
        {
            FindLanding();
            if (Lifting && Frame == Lift)
                Array.Clear(Projectile.localNPCImmunity);
            if (!Prototype && mine && Frame == Impact && clear)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), landing, Vector2.Zero,
                    ModContent.ProjectileType<SeventhPressSteam>(), Projectile.damage * 5 / 2,
                    Projectile.knockBack * .6f, Projectile.owner, -Gravity, 0, Facing);
        }
        if (Main.netMode != NetmodeID.Server)
            Animate();
    }

    // Keep the heel twenty tiles ahead. A floor stops it before the full airborne drop.
    private void FindLanding()
    {
        Vector2 cross = Projectile.Center + new Vector2(Facing * Offset, 0);
        int drop = MaxDrop;
        for (int y = -16; y <= drop + 2; y++)
        {
            Vector2 p = cross + Vector2.UnitY * (y * Gravity);
            Point cell = p.ToTileCoordinates();
            if (!WorldGen.InWorld(cell.X, cell.Y, 1))
            {
                landing = cross;
                clear = false;
                return;
            }
            Tile tile = Main.tile[cell.X, cell.Y];
            if (!tile.HasUnactuatedTile)
                continue;
            bool platform = Main.tileSolidTop[tile.TileType];
            if (platform ? Gravity < 0 || tile.TileFrameY != 0 : !Main.tileSolid[tile.TileType])
                continue;
            if (!SolidAt(tile, cell, p, platform))
                continue;
            drop = y - 2;
            break;
        }
        landing = cross + Vector2.UnitY * (Gravity * drop);
        clear = drop > -18 && ClearPath(Projectile.Center, landing);
        if (clear || drop <= 0 || !ClearPath(Projectile.Center, cross))
            return;

        // A ledge under the player can block a deep slash while leaving a level
        // strike open. Raise the heel along the same column until the haft clears.
        int low = 0, high = drop;
        while (high - low > 1)
        {
            int mid = (low + high) / 2;
            if (ClearPath(Projectile.Center, cross + Vector2.UnitY * (Gravity * mid)))
                low = mid;
            else
                high = mid;
        }
        landing = cross + Vector2.UnitY * (Gravity * low);
        clear = true;
    }

    private static bool SolidAt(Tile tile, Point cell, Vector2 p, bool platform)
    {
        float x = p.X - cell.X * 16, y = p.Y - cell.Y * 16;
        float depth = tile.Slope is SlopeType.SlopeDownLeft or SlopeType.SlopeUpLeft ? x : 16 - x;
        float top = tile.IsHalfBlock ? 8 : tile.TopSlope ? depth : 0;
        return y >= top && (!tile.BottomSlope || y <= 16 - depth) && (!platform || y < top + 1);
    }

    // CanHitLine treats even the empty part of a sloped or half tile as solid.
    // Walk only those end portions pixel by pixel; never skip the solid face.
    private static bool ClearEndpoint(ref Vector2 p, Vector2 end)
    {
        Vector2 step = (end - p).SafeNormalize(Vector2.Zero);
        while (true)
        {
            Point cell = p.ToTileCoordinates();
            if (!WorldGen.InWorld(cell.X, cell.Y, 1))
                return false;
            Tile tile = Main.tile[cell.X, cell.Y];
            if (!tile.HasUnactuatedTile || Main.tileSolidTop[tile.TileType] || !Main.tileSolid[tile.TileType])
                return true;
            if (SolidAt(tile, cell, p, false))
                return false;
            if (p == end)
                return true;
            p = Vector2.DistanceSquared(p, end) <= 1 ? end : p + step;
        }
    }

    internal static bool ClearPath(Vector2 a, Vector2 b) =>
        ClearEndpoint(ref a, b) && ClearEndpoint(ref b, a) && (a == b || Collision.CanHitLine(a, 1, 1, b, 1, 1));

    // Both collision and rendering sample this pose in the 288 x 96 artwork's coordinates.
    private readonly record struct Pose(Vector2 Pivot, Vector2 Along, Vector2 Down, float Grip, float Extension)
    {
        public Vector2 At(float x, float y)
        {
            // Only stretch the straight shaft. Enlarging the blade would raise the
            // entire haft above low targets when the heel touches the ground.
            float extra = Extension * Math.Clamp((x - ShaftStart) / (ShaftEnd - ShaftStart), 0, 1);
            return Pivot + (Along * (x + extra - Grip) + Down * (y - 48)) * Scale;
        }
    }

    private Pose Stroke(float frame)
    {
        float wind = -1.78f - .42f * MathHelper.SmoothStep(0, 1, Pressure / (float)Full);
        float end = 1.06f;
        float grip = 38;
        if (Heavy)
        {
            // Slide both hands along the haft so the cutting heel (200,95)
            // meets the surface precisely, even on stairs and inverted gravity.
            float dy = (landing.Y - Projectile.Center.Y) * Gravity;
            float axial = MathF.Sqrt(Offset * Offset + dy * dy - 47 * 47 * Scale * Scale);
            grip = 200 + BaseExtension - axial / Scale;
            end = MathF.Atan2(dy, Offset) - MathF.Atan2(47 * Scale, axial);
        }
        float t = Math.Clamp(frame / Impact, 0, 1);
        float drive = Heavy ? t * t : MathHelper.SmoothStep(0, 1, t);
        bool counter = Prototype && Heavy;
        if (counter && frame >= Lift - 1)
        {
            wind = -1.91f;
            drive = MathHelper.SmoothStep(1, 0, (frame - (Lift - 1)) / (Apex - Lift + 1));
        }
        float recover = MathHelper.SmoothStep(0, 1, counter ? (frame - Apex) / 3 :
            (frame - (Heavy ? 12 : 8)) / 6);
        float angle = MathHelper.Lerp(MathHelper.Lerp(wind, end, drive), -.74f, recover);
        float handle = MathHelper.Lerp(48, grip, drive * (1 - recover));
        // Extend only the shaft on deep drops so the butt stays behind the rear hand.
        float extra = Math.Max(0, 38 - handle);
        Vector2 axis = angle.ToRotationVector2();
        return new Pose(Projectile.Center, new(axis.X * Facing, axis.Y * Gravity),
            new(-axis.Y * Facing, axis.X * Gravity), handle + extra, BaseExtension + extra);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (targetHitbox.Contains(Projectile.Center.ToPoint()))
            return true;
        Vector2 contact = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        if (Vector2.DistanceSquared(Projectile.Center, contact) > 510 * 510 ||
            !ClearPath(Projectile.Center, contact))
            return false;
        // Keep adjacent samples closer than the blade width, including the fast return.
        float distance = 0;
        for (int i = 0; i <= 10; i++)
        {
            Pose pose = Stroke(Frame - i * .1f);
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                    pose.At(200, 90), pose.At(283, 55), 34f * Scale, ref distance) ||
                Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                    Projectile.Center, pose.At(285, 48), 36f, ref distance))
                return true;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Heavy)
            modifiers.SourceDamage *= Lifting ? 1.5f : 3f;
        modifiers.HitDirectionOverride = Facing;
    }

    // A shared life pool gets one hit per stroke and one across the entire steam front.
    internal static bool? Unspent(Projectile shot, NPC target) =>
        shot.localNPCImmunity[EbbNeedleThrust.Root(target)] != 0 ? false : null;

    internal static void Spend(Projectile shot, NPC target)
    {
        shot.localNPCImmunity[EbbNeedleThrust.Root(target)] = -1;
    }

    public override bool? CanHitNPC(NPC target) => Unspent(Projectile, target);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) => Spend(Projectile, target);
}
