using System;
using System.IO;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

internal static class StarKnotGlintTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    internal static void Run(StarKnotBossSystem state, NPC boss)
    {
        var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
        player.active = player.controlRight = true;
        player.mount = new Mount();
        player.grappling = [-1];
        player.width = 20;
        player.height = 42;
        player.gravDir = 1;
        var knot = new InertiaStarKnotPlayer { Equipped = true };
        typeof(ModType<Player, ModPlayer>).GetProperty("Entity").SetValue(knot, player);
        var draw = new PlayerDrawSet { drawPlayer = player, Position = new Vector2(90, 200) };
        bool Visible() => knot.TryGetGlints(draw, out _, out _);
        void RunFrames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                player.maxRunSpeed = player.accRunSpeed = 3;
                knot.PostUpdateRunSpeeds();
                knot.PostUpdate();
            }
        }

        Main.gameMenu = false;
        Main.netMode = NetmodeID.Server;
        RunFrames(60);
        Check(!Visible(), "Server must not render");
        Main.netMode = NetmodeID.MultiplayerClient;
        Check(!Visible(), "Server must not advance glints");
        knot.OnEnterWorld();
        RunFrames(59);
        Check(!Visible(), "Early flash");
        RunFrames(1);
        Check(knot.TryGetGlints(draw, out var a, out var b) && a.Size > b.Size && a.Size > 32 &&
            a.Position.X <= 90 && b.Position.X < a.Position.X && a.Position.Y > 230, "Entry at trailing foot");
        Main.netMode = NetmodeID.Server;
        Check(!Visible(), "No server visuals even with an active beat");
        Main.netMode = NetmodeID.MultiplayerClient;
        player.controlRight = false;
        player.controlLeft = true;
        player.velocity.Y = 2;
        player.gravDir = -1;
        RunFrames(1);
        Check(knot.TryGetGlints(draw, out a, out b) && a.Position.X >= 110 && b.Position.X > a.Position.X &&
            a.Position.Y is > 200 and < 212 && b.Position.Y is > 200 and < 212, "Air turn under inverted gravity");
        RunFrames(10);
        for (int i = 0; i < 180; i++)
        {
            RunFrames(1);
            Check(knot.TryGetGlints(draw, out a, out b) && Math.Max(a.Size, b.Size) <= 24 &&
                a.Position.X is >= 110 and < 129 && b.Position.X is >= 110 and < 129 &&
                a.Tint.A == 0 && b.Tint.A == 0, "Bounded steady run, no repeat flash");
        }

        draw.shadow = 0.5f;
        Check(!Visible(), "Duplicate afterimage");
        draw.shadow = 0;
        draw.headOnlyRender = true;
        Check(!Visible(), "Portrait");
        draw.headOnlyRender = false;
        knot.Hidden = true;
        RunFrames(20);
        Check(!Visible() && player.maxRunSpeed > 3.35f, "Hidden accessory still moves");
        knot.Hidden = false;
        Check(knot.TryGetGlints(draw, out a, out b) && Math.Max(a.Size, b.Size) <= 24, "Unhide without flash");
        knot.Equipped = false;
        Check(!Visible(), "Unequip");
        knot.Equipped = true;
        player.mount._active = true;
        Check(!Visible(), "Mount");
        player.mount._active = false;
        boss.active = true;
        Check(!Visible(), "Local boss appearing between update and draw");
        boss.active = false;
        using (var input = new BinaryReader(new MemoryStream([1])))
            state.NetReceive(input);
        Check(!Visible(), "Remote boss");
        RunFrames(1);
        state.ClearWorld();
        RunFrames(59);
        Check(!Visible(), "No residual glints after boss");
        RunFrames(1);
        Check(Visible(), "Fresh beat after boss");
        player.velocity.X = 0;
        Check(!Visible(), "Stopped against terrain");
        player.velocity.X = -3;
        player.controlLeft = false;
        RunFrames(1);
        Check(!Visible(), "Released input");
        player.controlLeft = true;
        RunFrames(60);
        Check(Visible(), "Restart");
        player.dead = true;
        knot.UpdateDead();
        player.dead = false;
        Check(!Visible(), "Death clears the beat");
        RunFrames(60);
        Check(Visible(), "Beat before exit");
        Main.gameMenu = true;
        Check(!Visible(), "World exit");
        knot.OnEnterWorld();
        Main.gameMenu = false;
        Check(!Visible(), "World re-entry");
        Main.gameMenu = true;
        Console.WriteLine("PASS star knot entry, 180 steady frames, turn, gravity, visibility, bosses and cleanup");
    }
}
