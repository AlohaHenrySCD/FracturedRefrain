using System;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class EbbNeedleThrust : ModProjectile
{
    internal const int Duration = 9;
    private const int StrikeFrame = 2;
    private const int ReturnFrame = 4;
    private const int LastHitFrame = 5;
    private const int SlideFrames = 6;
    private const float FullReach = 384f;
    private const float Gauge = 160f;
    private const float Width = 36f;
    private const int SideCount = 3;
    private const float AngleStep = 14f * MathF.PI / 180f / SideCount;

    // velocity holds the aim. ai[0] counts from release, ai[1] is the tide
    // (0 dry, 1 ready, 2 spent), ai[2] records the frame the slide started.
    private Player Owner => Main.player[Projectile.owner];
    private Vector2 Axis => Projectile.velocity.SafeNormalize(Vector2.UnitX * Owner.direction);
    private int Frame => (int)Projectile.ai[0];
    private bool Ready => Projectile.ai[1] == 1 && Frame >= ReturnFrame;
    private readonly (Vector2 Axis, float Reach)[] rays = new (Vector2, float)[2 * SideCount + 1];
    private float reach => rays[SideCount].Reach;
    private float maxReach;
    private bool Striking => Frame is >= StrikeFrame and <= LastHitFrame && (Frame < ReturnFrame || Projectile.ai[1] != 0);
    private bool wasDown, sliding, repeating, pendingRepeatSync;
    private int aimTimer, facing;

    public override string LocalizationCategory => "EbbNeedle.Projectiles";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 440;
        ProjectileID.Sets.HeldProjDoesNotUsePlayerGfxOffY[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        // The item source already supplies original damage, crit and armor penetration.
        // Let tML apply current player bonuses to those bases throughout a held combo.
        Projectile.ContinuouslyUpdateDamageStats = true;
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
    public override bool? CanDamage() => Striking && maxReach > 0 && Owner.HeldItem.ModItem is EbbNeedle ? null : false;

    private bool InputBlocked() => !Main.hasFocus || Owner.mouseInterface || Main.blockMouse ||
        !Main.mouseItem.IsAir || Main.mapFullscreen || Main.gameMenu || Main.ingameOptionsWindow ||
        PlayerInput.WritingText || Main.drawingPlayerChat || Owner.talkNPC >= 0 || Owner.chest != -1;

    public override void AI()
    {
        bool mine = Projectile.owner == Main.myPlayer;
        if ((uint)Projectile.owner >= Main.maxPlayers || !Owner.active || Owner.dead ||
            (mine && (Owner.HeldItem.ModItem is not EbbNeedle || Owner.noItems || Owner.CCed ||
                Owner.isOperatingAnotherEntity || (Frame == 0 && InputBlocked()))))
        {
            Projectile.Kill();
            return;
        }
        // The remote inventory packet can arrive after the projectile.
        if (Owner.HeldItem.ModItem is not EbbNeedle)
            return;

        bool down = mine && PlayerInput.Triggers.Current.MouseLeft;
        if (Frame > 0)
        {
            Projectile.ai[0]++;
            // Combine the repeat's aim and any first-frame hit in one update.
            // Releasing now only cancels the next stroke, not this sync.
            if (pendingRepeatSync && Frame == StrikeFrame)
            {
                Projectile.netUpdate = true;
                pendingRepeatSync = false;
            }
            repeating &= down && !InputBlocked();
        }
        else if (mine)
        {
            Projectile.velocity = (Main.MouseWorld - Owner.MountedCenter).SafeNormalize(Axis);
            if (!down || ++aimTimer >= 3)
            {
                repeating = down;
                Projectile.ai[0] = 1;
                Projectile.netUpdate = true;
            }
        }

        // A late press still gets the entire slide, also on observers.
        if (Frame >= Duration && Frame >= Projectile.ai[2] + SlideFrames)
        {
            // Observers wait briefly for the next stroke or the owner's kill packet.
            if (!mine)
                return;
            if (!repeating)
            {
                Projectile.Kill();
                return;
            }
            Projectile.velocity = (Main.MouseWorld - Owner.MountedCenter).SafeNormalize(Axis);
            Projectile.ai[0] = 1;
            Projectile.ai[1] = Projectile.ai[2] = 0;
            pendingRepeatSync = true;
        }

        // An observer still waiting for the first release must eventually time out.
        if (mine || Frame > 0)
            Projectile.timeLeft = 60;
        if (Frame == 1 || Frame == ReturnFrame)
            Array.Clear(Projectile.localNPCImmunity);
        Vector2 axis = Axis;
        // With vertical aim, movement input can change Owner.direction mid-slide.
        if (!sliding)
            facing = Math.Abs(axis.X) > .001f ? Math.Sign(axis.X) : Owner.direction;
        Owner.ChangeDir(facing);
        if (mine)
        {
            if (Ready && down && !wasDown && !InputBlocked() && CanSlide())
            {
                Projectile.ai[1] = 2;
                Projectile.ai[2] = Frame;
                sliding = true;
                Projectile.netUpdate = true;
            }
            if (sliding)
                Slide();
            wasDown = down;
        }

        Owner.heldProj = Projectile.whoAmI;
        Owner.SetDummyItemTime(2);
        // Bias level thrusts towards the feet, tapering to zero for vertical aim.
        Projectile.Center = Owner.MountedCenter + Vector2.UnitY * (6f * Owner.gravDir * Math.Abs(axis.X));
        float desired = Extension(Frame);
        maxReach = 0f;
        int sides = Striking ? SideCount : 0;
        for (int i = -sides; i <= sides; i++)
        {
            Vector2 direction = axis.RotatedBy(i * AngleStep);
            float length = ClearReach(direction, desired);
            rays[SideCount + i] = (direction, length);
            maxReach = Math.Max(maxReach, length);
        }
        if (Main.netMode != NetmodeID.Server)
            PoseAndSound();
    }

    private float Extension(int frame) => frame switch
    {
        0 => 230f,
        1 => 270f,
        < ReturnFrame => FullReach,
        _ => MathHelper.SmoothStep(FullReach, 210f, (frame - (Projectile.ai[1] != 0 ? ReturnFrame : ReturnFrame - 1)) / 4f)
    };

    // Clip the physical point and its highlights together. A wall never moves
    // the reward band closer to the wielder.
    private float ClearReach(Vector2 axis, float desired)
    {
        Vector2 from = Projectile.Center;
        if (Collision.CanHitLine(from, 1, 1, from + axis * desired, 1, 1))
            return desired;
        float low = 0, high = desired;
        for (int i = 0; i < 6; i++)
        {
            float mid = (low + high) * .5f;
            if (Collision.CanHitLine(from, 1, 1, from + axis * mid, 1, 1))
                low = mid;
            else
                high = mid;
        }
        return low;
    }

    private bool Touches(Rectangle box, float start)
    {
        // At full extension adjacent tips are 31.3 px apart, inside the 36 px band.
        foreach (var (axis, length) in rays)
        {
            if (length <= start)
                continue;
            Vector2 from = Projectile.Center + axis * start;
            float distance = 0f;
            if (box.Contains(from.ToPoint()) || Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(),
                from, Projectile.Center + axis * length, Width, ref distance))
                return true;
        }
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Striking && Touches(targetHitbox, 0) && Collision.CanHitLine(Projectile.Center, 1, 1,
            Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight()), 1, 1);

    internal static int Root(NPC npc)
    {
        if ((uint)npc.realLife < Main.maxNPCs)
            return npc.realLife;
        // The Eater has independent HP. Walk its current chain, bounded even if broken.
        for (int i = 0; i < Main.maxNPCs && npc.type is NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail; i++)
        {
            int next = (int)npc.ai[1];
            if ((uint)next >= Main.maxNPCs || Main.npc[next].type is not (NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody))
                break;
            npc = Main.npc[next];
        }
        return npc.whoAmI;
    }

    public override bool? CanHitNPC(NPC target) => Projectile.localNPCImmunity[Root(target)] != 0 ? false : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Projectile.localNPCImmunity[Root(target)] = -1;
        if (Projectile.owner != Main.myPlayer || Projectile.ai[1] != 0 || damageDone <= 0 ||
            Frame >= ReturnFrame || maxReach <= Gauge || !Touches(target.Hitbox, Gauge))
            return;
        Projectile.ai[1] = 1;
        Projectile.netUpdate = true;
    }

    private bool CanSlide() => !Owner.mount.Active && !Owner.pulley && Owner.grappling[0] < 0 && !Owner.tongued;

    // Translate only along the ground axis. Ordinary velocity, gravity, hurt
    // cooldowns and fall distance stay entirely under the player's control.
    private void Slide()
    {
        bool first = Frame == (int)Projectile.ai[2];
        Vector2 delta = new(-2f * facing, 0f);
        for (int i = 0; i < 5; i++)
        {
            Vector2 next = Owner.position + delta;
            if (!CanSlide() || next.X < Main.leftWorld + 656 || next.X + Owner.width > Main.rightWorld - 672 ||
                Collision.TileCollision(Owner.position, delta, Owner.width, Owner.height, gravDir: (int)Owner.gravDir) != delta ||
                Collision.SolidCollision(next, Owner.width, Owner.height))
            {
                StopSlide();
                return;
            }
            Owner.position = next;
        }
        if (Frame - Projectile.ai[2] >= SlideFrames - 1)
            StopSlide();
        else if (first)
            SyncPosition();
    }

    private void SyncPosition()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: Projectile.owner);
    }

    private void StopSlide()
    {
        sliding = false;
        SyncPosition();
    }

    public override void OnKill(int timeLeft)
    {
        if (sliding && Projectile.owner == Main.myPlayer && (uint)Projectile.owner < Main.maxPlayers && Owner.active && !Owner.dead)
            StopSlide();
    }
}
