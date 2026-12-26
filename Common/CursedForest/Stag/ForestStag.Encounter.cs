using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class ForestStag
{
    private const int LockTime = 32;
    private int Warning => Move switch
    {
        Motion.Ram or Motion.Buck => 67,
        Motion.Release => 42,
        Motion.Canter => 65,
        _ => 61 - tempo * 8
    };
    private int Travel => Move switch
    {
        Motion.Leap or Motion.Buck => 53 - tempo * 4,
        _ => Math.Max(18, (int)MathF.Ceiling(Math.Abs(end.X - start.X) /
            (Move == Motion.Canter ? 6.5f : 19 + tempo * 2)))
    };
    private int Impact => Warning + Travel;
    private int Duration => Move switch
    {
        Motion.Sleep or Motion.Rest => 0,
        Motion.Wake => 174,
        Motion.Stomp => 172 - 12 * tempo,
        Motion.Rain => 196 - 15 * tempo,
        Motion.Fall => 118,
        Motion.Release => Impact + 142,
        Motion.Buck or Motion.Ram => Impact + 77,
        _ => Impact + 53 - tempo * 8
    };
    private static float Ease(float t) => MathHelper.SmoothStep(0, 1, Math.Clamp(t, 0, 1));
    private bool Charging => Move is Motion.Rush or Motion.Ram;
    private bool Jumping => Move is Motion.Leap or Motion.Buck;

    // Only the lit forehooves are dangerous on the crossing. An ordinary
    // jump clears the sweep, even with wings suppressed by the curse.
    private bool Striking => Charging && Age > Warning && Age <= Impact ||
        Jumping && Age > Impact - 12 && Age < Impact + 6;
    private Rectangle Contact => Jumping
        ? new Rectangle((int)NPC.Bottom.X - 70, (int)NPC.Bottom.Y - 48, 140, 48)
        : new Rectangle((int)NPC.Bottom.X + NPC.spriteDirection * 56 - 38, (int)NPC.Bottom.Y - 40, 76, 40);

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        ForestStory.Exploring && Inside(target) && Striking;

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        npcHitbox = Contact;
        return false;
    }

    private Vector2 Position(int t)
    {
        if (Move is Motion.Fall or Motion.Wake)
            return Vector2.Lerp(start, end, Ease(t / 38f));
        if (Move == Motion.Rain)
            return Vector2.Lerp(start, end, .63f * Ease(t / (float)Duration));
        if (Move == Motion.Release && t >= Impact + 45)
            return Vector2.Lerp(end, Feet(Bed, Road), Ease((t - Impact - 45) / 92f));
        if (!Charging && !Jumping && Move is not (Motion.Release or Motion.Canter))
            return start;
        float f = Math.Clamp((t - Warning) / (float)Travel, 0, 1);
        Vector2 at = Vector2.Lerp(start, end, f);
        if (Jumping)
            at.Y -= 4 * f * (1 - f) * (Move == Motion.Buck ? 188 : 228);
        if (Jumping && end.Y < Road * 16 && t > Impact)
        {
            int drop = Impact + (Move == Motion.Buck ? 36 : 10);
            at.Y = MathHelper.Lerp(end.Y, Road * 16, Ease((t - drop) / (float)(Duration - drop)));
        }
        return at;
    }

    private static Vector2 Beacon(int index)
    {
        Point p = Lamps[index];
        return Feet(p.X, p.Y - 2);
    }

    private Vector2 Escort => Vector2.Lerp(Beacon(0), Beacon(1), Progress) -
        Vector2.UnitY * (16 + 42 * MathF.Sin(Progress * MathF.PI * 3) * MathF.Sin(Progress * MathF.PI * 3));
    private Vector2 Knot => Route == Path.LowKnot ? Feet(930, 440) : Feet(968, 432);
    private Vector2 Saddle => NPC.Bottom - Vector2.UnitY * 140;
    private static bool At(Vector2 at, float range, bool descending = false)
    {
        foreach (Player p in Main.ActivePlayers)
            if (ForestWorld.Online(p) && (!descending || p.velocity.Y > .1f || p.controlDown) && p.WithinRange(at, range))
                return true;
        return false;
    }

    // The three signals test staying with a moving light, baiting a strike
    // on two ledges and intercepting the lantern on a moving saddle.
    private bool FollowTrail()
    {
        if (Move is Motion.Ram or Motion.Buck)
            return false;
        if (Route == Path.Escort && At(Escort, 125))
        {
            Progress = Math.Min(1, Progress + 1f / 824);
            if (Authority && Progress >= 1)
            {
                Begin(Motion.Ram, Feet(WestBank, Road));
                Say("Clear");
                return true;
            }
        }
        else if (Route is Path.LowKnot or Path.HighKnot)
        {
            Progress = Math.Clamp(Progress + (At(Knot - Vector2.UnitY * 22, 43) ? 1 : -2), 0, LockTime);
            if (Authority && Progress >= LockTime)
            {
                Begin(Motion.Buck, Knot);
                return true;
            }
        }
        else if (Authority && Route == Path.Saddle && Move == Motion.Canter && Age >= Warning - 12 &&
            Age <= Impact && At(Saddle, 52, descending: true))
        {
            Begin(Motion.Release, Feet(905, Road));
            return true;
        }
        return false;
    }

    private void Attack(Player player)
    {
        if (Move is Motion.Ram or Motion.Buck && Age == Impact)
        {
            SetPath(Route switch
            {
                Path.Escort => Path.WestLamp,
                Path.LowKnot => Path.HighKnot,
                _ => Path.EastLamp
            });
            Say(Hint);
        }
        if (Move == Motion.Stomp && (Age == 3 || Age == 83 - tempo * 7))
        {
            float height = Age == 3 ? 21 : Math.Max(21, Road * 16 - player.Center.Y);
            foreach (int side in new[] { -1, 1 })
                Shoot(NPC.Bottom - Vector2.UnitY * height, new Vector2(side * (13 + tempo), 0), 35, 44, StagEmber.Wave);
        }
        if (Move == Motion.Rain && (Age == 4 || Age == 61 - tempo * 6 || Age == 118 - tempo * 12))
        {
            // Each volley snapshots a new player. The gap is wider than two
            // bodies, so a late dodge doesn't require leaving the platform.
            Player mark = FindTarget(Age == 4 ? player.whoAmI : player.whoAmI + 1) ?? player;
            int lean = Age == 4 ? 0 : Age < 75 ? 4 : -4;
            for (int i = -2 - tempo; i <= 2 + tempo; i++)
            {
                Vector2 origin = mark.Center + new Vector2(i * 92 - lean * 24, -384);
                Shoot(origin, new Vector2(lean, 16), 32, 40 - tempo * 3, StagEmber.Drop);
            }
        }
        if (Move == Motion.Leap && Age == Impact)
            for (int i = -2 - tempo; i <= 2 + tempo; i++)
            {
                Vector2 shot = -Vector2.UnitY.RotatedBy(i * 1.45f / (2 + tempo)) * 11;
                Shoot(end - Vector2.UnitY * 24, shot, 33, 30, StagEmber.Drop);
            }
    }

    private void Next(Player player)
    {
        NPC.target = (FindTarget(player.whoAmI + 1) ?? player).whoAmI;
        if (Route == Path.Saddle)
        {
            Begin(Motion.Canter, Feet(NPC.Bottom.X > Feet(955).X ? WestBank : EastBank, Road));
            return;
        }

        Player target = Main.player[NPC.target];
        int tile = Math.Clamp(target.Center.ToTileCoordinates().X, 904, 1005);
        int side = Feet(tile).X < NPC.Bottom.X ? -1 : 1;
        Motion attack = (turn++ % 6) switch
        {
            0 or 4 => Motion.Rush,
            1 or 5 => Motion.Rain,
            2 => Motion.Leap,
            _ => Motion.Stomp
        };
        if (attack == Motion.Rush)
        {
            tile = Math.Clamp(tile + 12 * side, 904, 1005);
            if (Math.Abs(Feet(tile).X - NPC.Bottom.X) < 230)
                attack = Motion.Leap;
        }
        int landing = Road;
        if (attack == Motion.Leap)
        {
            // Pick a real foothold below a high target. Once the landing
            // mark appears, a drop through that platform always dodges it.
            for (int y = Math.Max(422, (int)target.Bottom.Y / 16 - 1); y < Road; y++)
            {
                Tile t = Main.tile[tile, y];
                if (t.HasUnactuatedTile && Main.tileSolidTop[t.TileType])
                {
                    landing = y;
                    break;
                }
            }
        }
        Begin(attack, Feet(tile, landing));
    }

    private void Shoot(Vector2 p, Vector2 v, int damage, int wait, int style)
    {
        Projectile.NewProjectile(NPC.GetSource_FromAI(), p, v, ModContent.ProjectileType<StagEmber>(),
            damage, 0, Main.myPlayer, NPC.whoAmI, style, -wait);
    }

    private void ClearShots()
    {
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is StagEmber && shot.ai[0] == NPC.whoAmI)
                shot.Kill();
    }
}
