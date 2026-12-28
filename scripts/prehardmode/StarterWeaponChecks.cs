using System;
using FracturedRefrain.Content.Projectiles;
using FracturedRefrain.DrawLayers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.ModLoader;

internal static class StarterWeaponChecks
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static T Create<T>() where T : ModProjectile, new()
    {
        T shot = new();
        var p = new Projectile { active = true, owner = 1, velocity = Vector2.UnitX };
        typeof(ModType<Projectile, ModProjectile>).GetProperty("Entity").SetValue(shot, p);
        shot.SetDefaults();
        p.Center = new Vector2(400, 400);
        Color tint = Color.Black;
        Check(!shot.PreDraw(ref tint) && tint == Color.Black, $"Server drawing {typeof(T).Name}");
        return shot;
    }

    internal static void Run()
    {
        Check(Main.netMode == NetmodeID.Server, "Starter checks require server mode");
        CheckImpacts();
        var echo = Create<StarEcho>();
        Check(echo.Projectile.timeLeft == 23 && !echo.ShouldUpdatePosition(), "Fixed echo");
        for (int left = 23; left > 0; left--)
        {
            echo.Projectile.timeLeft = left;
            echo.AI();
            Check((echo.CanDamage() == null) == (left is >= 5 and <= 8), $"Echo frame {left}");
        }
        Check(echo.Colliding(default, new Rectangle(469, 399, 2, 2)) == true &&
            echo.Colliding(default, new Rectangle(399, 399, 2, 2)) == false, "Echo arc vs hand");

        // Simulate the client update/draw boundary with textures still unloaded and menu dust disabled.
        Main.netMode = NetmodeID.MultiplayerClient;
        Color light = Color.White;
        for (int left = 23; left > 0; left--)
        {
            echo.Projectile.timeLeft = left;
            bool active = echo.CanDamage() != false;
            echo.AI();
            echo.Projectile.timeLeft--;
            Check(!echo.PreDraw(ref light) && echo.ShowingCut == active, $"Echo glint frame {left}");
        }
        Main.netMode = NetmodeID.Server;

        for (int kind = 0; kind < 3; kind++)
        {
            var stone = Create<FloatstonePebble>();
            Projectile p = stone.Projectile;
            p.ai[0] = kind;
            p.velocity *= kind == 2 ? 8 : 16;
            stone.AI();
            Check(p.timeLeft == (kind == 2 ? 10 : 55) && p.penetrate == 1 && p.tileCollide &&
                p.velocity == Vector2.UnitX * (kind == 2 ? 8 : 16), $"Stone path {kind}");
        }

        var target = new NPC { realLife = 7 };
        var plane = Create<ClockworkPlaneMinion>();
        plane.Projectile.ai[1] = 1;
        for (int frame = 0; frame <= 27; frame++)
        {
            plane.Projectile.ai[0] = frame;
            Check((plane.CanDamage() == null) == (frame is >= 13 and <= 24), $"Plane frame {frame}");
        }
        plane.Projectile.ai[0] = 15;
        plane.OnHitNPC(target, default, 1);
        Check(plane.CanHitNPC(target) == false, "Shared body immunity");
        plane.Projectile.ai[1] = 0;
        Check(plane.CanDamage() == false, "No damage on recall");

        var chalk = Create<ChalkStroke>();
        var a = chalk.Projectile.Center;
        var b = a + new Vector2(160, 0);
        var c = a + new Vector2(0, 160);
        chalk.Projectile.ai[0] = b.X;
        chalk.Projectile.ai[1] = b.Y;
        static Rectangle Box(Vector2 center) => Utils.CenteredRectangle(center, new Vector2(2));
        Check(chalk.NearestStroke(Box(a + new Vector2(80, 2)), out var ray) == (a + b) / 2 &&
            ray == b - a, "Chalk ray bearing");
        Check(chalk.Projectile.timeLeft == 10 && !chalk.ShouldUpdatePosition(), "Instant chalk");
        chalk.OnHitNPC(target, default, 1);
        Check(chalk.CanDamage() == null, "Second chalk hit");
        chalk.OnHitNPC(target, default, 1);
        Check(chalk.CanDamage() == false && chalk.CanHitNPC(target) == false, "Third chalk hit");
        chalk.Projectile.ai[2] = 1;
        chalk.Projectile.velocity = c - a;
        Check(chalk.CanDamage() == null && !ChalkStroke.ThinTriangle(a, b, c, out _, out _), "Three edges");
        foreach (var (start, end) in new[] { (a, b), (b, c), (c, a) })
        {
            Vector2 point = (start + end) / 2;
            Check(chalk.Colliding(default, Box(point)) == true &&
                chalk.NearestStroke(Box(point), out var edge) == point && edge == end - start, "Triangle edge and hit bearing");
        }
        Check(chalk.NearestStroke(Box(a + new Vector2(20, 20)), out var burst) == a &&
            burst.X > 0 && burst.Y > 0, "Burst beyond edge widths has radial bearing");
        var corner = Utils.CenteredRectangle(a + new Vector2(32), new Vector2(20));
        Check(chalk.Colliding(default, corner) == true && !ClockLines.Hit(corner, a, b, 26) &&
            !ClockLines.Hit(corner, b, c, 26) && !ClockLines.Hit(corner, c, a, 26), "Corner only grazes the burst");
        Check(chalk.NearestStroke(corner, out var graze) == a &&
            graze.X > 0 && graze.X == graze.Y, "Burst corner glint points away from A");
        var wide = Utils.CenteredRectangle(a + new Vector2(42, 30), new Vector2(64, 8));
        Check(!ClockLines.Hit(wide, a, b, 26) && ClockLines.Hit(wide, c, a, 26) &&
            chalk.NearestStroke(wide, out var vertical) == a + new Vector2(0, 30) && vertical == a - c,
            "Ignore the closer horizontal edge when only the vertical edge touched");
        var both = Box(a + new Vector2(5, 9));
        Check(ClockLines.Hit(both, a, b, 26) && ClockLines.Hit(both, c, a, 26) &&
            chalk.NearestStroke(both, out var closest) == a + new Vector2(0, 9) && closest == a - c,
            "Prefer the nearest touching edge over another edge and the burst");
        Check(chalk.NearestStroke(Box((b + c) / 2 + new Vector2(4)), out var opposite) == (b + c) / 2 &&
            opposite == c - b, "Project an offset target onto the opposite edge");
        Check(chalk.Colliding(default, new Rectangle(450, 450, 2, 2)) == false, "Hollow triangle");
        foreach (var point in new[] { a, b, (a + b) / 2, (a + b) / 2 + Vector2.UnitY })
            Check(ChalkStroke.ThinTriangle(a, b, point, out var from, out var to) &&
                Vector2.Distance(from, to) == 160, "Single visible span");
        chalk.Projectile.ai[0] = a.X;
        Check(chalk.NearestStroke(Box((a + c) / 2), out var remaining) == (a + c) / 2 &&
            remaining == c - a, "Skip coincident edge");
        chalk.Projectile.velocity = Vector2.Zero;
        Check(ChalkStroke.ThinTriangle(a, a, a, out _, out _) &&
            chalk.NearestStroke(Box(a), out var fallback) == a && fallback == Vector2.UnitX &&
            chalk.NearestStroke(corner, out var coincident) == a && coincident == graze &&
            chalk.Colliding(default, new Rectangle(422, 422, 2, 2)) == true &&
            chalk.Colliding(default, new Rectangle(425, 425, 2, 2)) == false, "Coincident 48px burst");
        chalk.Projectile.timeLeft--;
        Check(chalk.CanDamage() == false, "Afterglow cannot hit");
        Check(StarterWeaponVfx.Visibility(new Projectile { owner = Main.myPlayer }) == 1 &&
            StarterWeaponVfx.Visibility(new Projectile { owner = (Main.myPlayer + 1) % 255 }) < 1, "Ally trail brightness");
        Console.WriteLine("PASS starter weapon server guards, echo draw timing, stones, dive windows, chalk edges and overlap");
    }

    private static void CheckImpacts()
    {
        var saved = (Main.screenPosition, Main.screenWidth, Main.screenHeight, Main.GameViewMatrix,
            Main.Camera, Main.netMode, Main.dedServ, Main.gameMenu);
        try
        {
            Main.Camera = new Camera();
            Main.GameViewMatrix = new SpriteViewMatrix(null);
            Main.gameMenu = false;
            StarterWeaponVfx.Hit(Vector2.Zero, 0, Color.White);
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.dedServ = false;
            StarterWeaponVfx.Hit(Vector2.Zero, 0, Color.White); // No sprite batch or graphics device.

            // Exercise tML's scaled camera getters with a device-free viewport.
            Main.screenPosition = new Vector2(3000.5f, 1700.25f);
            Main.screenWidth = 1600;
            Main.screenHeight = 960;
            Main.GameViewMatrix.SetViewportOverride(new Viewport(0, 0, 1600, 960));
            Vector2 center = Main.screenPosition + new Vector2(800, 480);
            var budget = new StarterWeaponVfx.ImpactBudget();
            ulong tick = 0;
            foreach (float zoom in new[] { .8f, 1f, 2f })
            {
                Main.GameViewMatrix.Zoom = new Vector2(zoom);
                foreach (Vector2 side in new[] { Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY })
                {
                    Vector2 edge = center + side * new Vector2(800, 480) / zoom;
                    bool Take(Vector2 at, bool split = false) => budget.TryTake(Main.Camera, at, tick, split);
                    tick++;
                    for (int i = 0; i < 7; i++)
                        Check(!Take(edge + side * 49, i % 2 == 0), $"Off-screen at {zoom}");
                    Check(Take(edge - side) && Take(edge + side * 48), $"Inside and on margin at {zoom}");
                    Check(Take(center) && Take(center) && Take(center) && !Take(center), "Five ordinary hits");
                    Check(Take(edge, true) && !Take(center, true), "Reserved split and total cap");
                    tick++;
                    Check(Take(center, true), "Early split");
                    for (int i = 0; i < 5; i++)
                        Check(Take(center), "Remaining ordinary slots");
                    Check(!Take(center) && !Take(center, true), "Six total in either order");
                }
            }
        }
        finally
        {
            (Main.screenPosition, Main.screenWidth, Main.screenHeight, Main.GameViewMatrix,
                Main.Camera, Main.netMode, Main.dedServ, Main.gameMenu) = saved;
        }
        Console.WriteLine("PASS starter impacts: zoomed camera edges, off-screen rejection, split priority and six-hit cap");
    }
}
