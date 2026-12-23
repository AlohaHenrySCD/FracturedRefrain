using System;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Tools;
using Terraria;
using Terraria.Localization;

namespace FracturedRefrain.Content.NPCs;

public sealed partial class Fer
{
    private bool heardJugGreeting;
    private uint? firstJugStep;
    private int jugStepDirection;

    private static bool CanReactToJug => !NPC.downedMoonlord && ShatteredFirmamentSystem.InMainWorld;
    private static bool HoldingFullJug(Player player) => player.HeldItem is { IsAir: false, ModItem: FilledSilverJug };

    private string JugGreeting()
    {
        string key = heardJugGreeting ? "Again" : "First";
        heardJugGreeting = true;
        return Language.GetTextValue("Mods.FracturedRefrain.FerSilverJug." + key);
    }

    // Authority only. Passive town AI brakes each impulse by 0.1 px/tick.
    // Leave the walk timer, housing and conversation states to vanilla.
    private void TryStepBackFromJug()
    {
        if (!CanReactToJug)
            return;

        const uint secondStep = 20, cooldown = 300;
        uint now = Main.GameUpdateCount;
        uint elapsed = unchecked(now - firstJugStep.GetValueOrDefault());
        if (firstJugStep.HasValue && elapsed != secondStep && elapsed < cooldown)
            return;

        Player nearest = null;
        bool talking = false;
        foreach (Player player in Main.ActivePlayers)
        {
            talking |= player.talkNPC == NPC.whoAmI;
            if (player.dead || player.ghost || !player.WithinRange(NPC.Center, 160f) || !HoldingFullJug(player))
                continue;
            if (nearest == null || player.DistanceSQ(NPC.Center) < nearest.DistanceSQ(NPC.Center))
                nearest = player;
        }

        if (nearest == null)
        {
            if (elapsed >= cooldown)
                firstJugStep = null;
            return;
        }

        // Re-arm only after the holder has put the jug away or left.
        bool second = firstJugStep.HasValue;
        if ((second && elapsed != secondStep) || talking || NPC.wet || NPC.ai[0] != 0f ||
            NPC.ai[1] < (second ? 18 : 38) || NPC.velocity.X != 0f || NPC.velocity.Y != 0f ||
            !nearest.WithinRange(NPC.Center, second ? 128f : 112f) || RehearsalSystem.InRange(nearest))
            return;

        int direction = Math.Sign(NPC.Center.X - nearest.Center.X);
        if (direction == 0 || (second && direction != jugStepDirection) ||
            !Collision.CanHitLine(NPC.Center, 1, 1, nearest.Center, 1, 1) ||
            !HasDryFooting(direction * (second ? 16 : 32)) || AnyActiveBoss() ||
            HasNearbyHostileThreat(RetreatSafeCheckRadius))
            return;

        firstJugStep ??= now;
        jugStepDirection = direction;
        NPC.direction = -direction;
        NPC.velocity.X = 1.6f * direction;
        NPC.netUpdate = true;
    }

    private bool HasDryFooting(int distance)
    {
        int left = (int)(NPC.Left.X + Math.Min(0, distance)) / 16;
        int right = (int)(NPC.Right.X + Math.Max(0, distance)) / 16;
        int top = (int)NPC.Top.Y / 16;
        int floor = (int)NPC.Bottom.Y / 16;
        if (!WorldGen.InWorld(left, top, 2) || !WorldGen.InWorld(right, floor, 2))
            return false;

        for (int x = left; x <= right; x++)
        {
            if (!WorldGen.SolidTile(x, floor))
                return false;
            for (int y = top; y < floor; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.LiquidAmount > 0 || tile.HasUnactuatedTile && Main.tileSolid[tile.TileType])
                    return false;
            }
        }
        return true;
    }
}
