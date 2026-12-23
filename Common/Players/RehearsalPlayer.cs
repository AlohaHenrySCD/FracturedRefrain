using System;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class RehearsalPlayer : ModPlayer
{
    internal long Ticket;
    internal bool Playing;
    private int moved, swinging, recovery;
    private uint? lastJoin;

    internal bool TryJoin(long ticket)
    {
        if (Playing || (lastJoin is uint last && unchecked(Main.GameUpdateCount - last) < 30))
            return false;
        lastJoin = Main.GameUpdateCount;
        if (Ticket == 0)
            Ticket = ticket;
        Playing = true;
        moved = swinging = recovery = 0;
        return true;
    }

    public override void PlayerDisconnect()
    {
        Playing = false;
        Ticket = 0;
        lastJoin = null;
    }

    public override void PostUpdate()
    {
        if (!Playing || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (!RehearsalSystem.InRange(Player))
        {
            Playing = false;
            return;
        }
        if (recovery > 0)
            recovery--;
        if (moved > 0)
            moved--;
        if (swinging > 0)
            swinging--;
        if (Player.CCed || Player.noItems)
            return;

        if ((Player.controlLeft || Player.controlRight) && Math.Abs(Player.velocity.X) > 0.15f ||
            Player.controlJump && Player.velocity.Y < -0.1f)
            moved = 16;
        if (Player.itemAnimation > 0 && Player.HeldItem.damage > 0)
            swinging = 15;
    }

    internal bool ActiveShooter => Playing && swinging > 0 && !Player.CCed && !Player.noItems &&
        Player.HeldItem is { damage: > 0, shoot: > 0 };

    internal bool Ready => Playing && recovery == 0 && !Player.CCed && !Player.noItems;

    internal bool Touches(Projectile ball)
    {
        if (!Ready)
            return false;

        Rectangle head = new((int)Player.position.X - 4, (int)Player.position.Y - 6, Player.width + 8, 19);
        if (moved > 0 && ball.velocity.Y > Player.velocity.Y && head.Intersects(ball.Hitbox))
            return true;

        // MeleeEffects only runs on the owning client. Reconstruct the live swing on the server.
        Item sword = Player.HeldItem;
        if (Player.itemAnimation <= 0 || sword.damage <= 0 || sword.noMelee || !sword.CountsAsClass(DamageClass.Melee))
            return false;
        float reach = Math.Clamp(sword.Size.Length() * Player.GetAdjustedItemScale(sword), 24f, 100f);
        Vector2 hand = Player.MountedCenter;
        float angle = Player.itemRotation - Player.direction * MathHelper.PiOver4 * Player.gravDir;
        Vector2 tip = hand + angle.ToRotationVector2() * (reach * Player.direction);
        float distance = 0;
        return Collision.CheckAABBvLineCollision(ball.position, ball.Size, hand, tip, 18f, ref distance);
    }

    internal void RecoveredBall()
    {
        recovery = 14;
        moved = 0;
    }
}
