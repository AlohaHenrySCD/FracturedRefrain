using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverHoldout
{
    private const int LungeFrames = 6;
    private const int LungeDistance = 8 * 16;
    private bool lungeClosed;
    private double lungeTravel;

    // Local input only. Match the nearest of eight screen directions, including with reversed gravity.
    private bool HoldsLungeDirection()
    {
        var keys = PlayerInput.Triggers.Current;
        if ((keys.Left && keys.Right) || (keys.Up && keys.Down))
            return false;
        Vector2 aim = Aim;
        float threshold = MathF.Sin(MathHelper.Pi / 8f);
        int x = Math.Abs(aim.X) < threshold ? 0 : Math.Sign(aim.X);
        int y = Math.Abs(aim.Y) < threshold ? 0 : Math.Sign(aim.Y * Owner.gravDir);
        return keys.Left == (x < 0) && keys.Right == (x > 0) && keys.Up == (y < 0) && keys.Down == (y > 0);
    }

    private void UpdateLunge()
    {
        int tick = ActionFrame - (CutFrame - LungeFrames);
        if (lungeClosed || tick < 0 || tick >= LungeFrames)
            return;
        if (Owner.mount.Active || Owner.pulley || Owner.grappling[0] >= 0 || Owner.tongued ||
            Owner.isOperatingAnotherEntity || !HoldsLungeDirection())
        {
            if (lungeTravel > 0)
                StopLunge();
            return;
        }

        // Distribute whole pixels across six ticks. Never carry a blocked axis along a wall.
        bool first = lungeTravel == 0;
        int pixels = (tick + 1) * LungeDistance / LungeFrames - tick * LungeDistance / LungeFrames;
        Vector2 start = Owner.position;
        Vector2 direction = Aim;
        for (int step = 1; step <= 4; step++)
        {
            Vector2 next = start + direction * (pixels * step / 4f);
            // World coordinates round at large X. Charge the actual step, not the requested one.
            if (lungeTravel + Vector2.Distance(Owner.position, next) > LungeDistance)
                next = Owner.position + direction * Math.Max(0f, (float)(LungeDistance - lungeTravel) - 0.03125f);
            Vector2 delta = next - Owner.position;
            if (!ClearStep(next, delta))
            {
                StopLunge();
                return;
            }
            lungeTravel += delta.Length();
            Owner.position = next;
        }
        if (tick == LungeFrames - 1)
            StopLunge();
        else if (first)
            SyncLunge();
    }

    private bool ClearStep(Vector2 next, Vector2 delta)
    {
        // Player.BordersMovement clamps the body to a 640 px margin plus 16/32 px.
        int width = Owner.width, height = Owner.height;
        return next.X >= Main.leftWorld + 656 && next.X + width <= Main.rightWorld - 672 &&
            next.Y >= Main.topWorld + 656 && next.Y + height <= Main.bottomWorld - 672 &&
            (!SkyAiWorldSystem.HiddenArcades || next.Y >= FirmamentTerrain.SkyTop * 16f) &&
            Collision.TileCollision(Owner.position, delta, width, height, gravDir: (int)Owner.gravDir) == delta &&
            !Collision.SolidCollision(next, width, height);
    }

    private void StopLunge()
    {
        if (!lungeClosed && lungeTravel > 0)
            SyncLunge();
        lungeClosed = true;
    }

    private void SyncLunge()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: Projectile.owner);
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer && (uint)Projectile.owner < Main.maxPlayers && Owner.active && !Owner.dead)
            StopLunge();
    }
}
