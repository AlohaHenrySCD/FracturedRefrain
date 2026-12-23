using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

// Only the local explorer needs a history. Teammates receive the two upcoming legs.
public sealed class TrailRoute : ModSystem
{
    private const int Limit = 1024;
    private readonly List<Vector2> points = new(Limit);
    private Vector2 previous;
    private bool returning;
    private int update;

    public override void ClearWorld()
    {
        points.Clear();
        returning = false;
        update = 0;
    }

    private void Stop(Player player)
    {
        if (returning) TrailGuide.Stop(player);
        returning = false;
        update = 0;
    }

    internal void Toggle(Player player, bool reset)
    {
        if (reset)
        {
            Stop(player);
            points.Clear();
            TrailTool.Tell(player, "Reset");
        }
        else if (returning)
        {
            Stop(player);
            // If the player wandered off while following arrows, don't splice a
            // fictitious long segment across the unmapped detour.
            if (points.Count > 0 && (!player.WithinRange(points[^1], 96) ||
                !Collision.CanHitLine(player.Center, 1, 1, points[^1], 1, 1)))
                points.Clear();
            TrailTool.Tell(player, points.Count > 0 ? "Recording" : "Reset");
        }
        else if (points.Count == 0 || (points.Count == 1 && player.WithinRange(points[0], 24)))
            TrailTool.Tell(player, "Short");
        else
        {
            returning = true;
            TrailTool.Tell(player, "Returning");
        }
    }

    public override void PostUpdatePlayers()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu) return;
        Player player = Main.LocalPlayer;
        if (!player.active || player.dead || player.ghost || player.Center.Y < Main.worldSurface * 16 ||
            !(player.HasItem(ModContent.ItemType<ReturnSpool>()) || player.HasItem(ModContent.ItemType<KeeperLantern>())))
        {
            Stop(player);
            points.Clear();
            return;
        }

        Vector2 here = player.Center;
        if (points.Count > 0 && !player.WithinRange(previous, 96))
        {
            // A recall, a warp or a discontinuity cannot become a walkable segment.
            Stop(player);
            points.Clear();
        }
        previous = here;

        if (returning)
        {
            Trim(here);
            if (points.Count == 0)
            {
                Stop(player);
                TrailTool.Tell(player, "Arrived");
            }
            else if (--update <= 0)
            {
                update = 10;
                int turn = NextTurn(here, points.Count - 1);
                int beyond = turn > 0 ? NextTurn(points[turn], turn - 1) : turn;
                TrailGuide.Return(player, points[turn], points[beyond]);
            }
            return;
        }

        if (points.Count > 0 && player.WithinRange(points[^1], 31)) return;
        // Keep the old junction itself when unwinding a detour.
        Trim(here);
        if (points.Count > 0 && player.WithinRange(points[^1], 31)) return;
        if (points.Count == Limit) points.RemoveAt(0);
        points.Add(here);
    }

    private void Trim(Vector2 here)
    {
        for (int i = points.Count - 1; i >= 0; i--)
        {
            if (Vector2.DistanceSquared(here, points[i]) > 24 * 24 ||
                !Collision.CanHitLine(here, 1, 1, points[i], 1, 1)) continue;
            int remove = returning ? i : i + 1;
            points.RemoveRange(remove, points.Count - remove);
            return;
        }
    }

    // Collapse straight runs only for display. Never cut a bend or a separating wall.
    private int NextTurn(Vector2 from, int index)
    {
        Vector2 direction = (points[index] - from).SafeNormalize(Vector2.Zero);
        while (index > 0)
        {
            Vector2 next = points[index - 1];
            Vector2 leg = (next - points[index]).SafeNormalize(Vector2.Zero);
            if (Vector2.Dot(leg, direction) < .94f || Vector2.DistanceSquared(from, next) > 192 * 192 ||
                !Collision.CanHitLine(from, 1, 1, next, 1, 1)) break;
            index--;
        }
        return index;
    }
}
