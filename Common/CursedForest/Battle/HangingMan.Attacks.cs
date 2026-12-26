using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class HangingMan
{
    // Only the authority draws from the deck. Clients need just the active move and its two anchors.
    private int round;
    private Act[] deck;

    private Act DrawAttack()
    {
        if (round == 0)
        {
            deck = Phase switch
            {
                1 => [Act.Pull, Act.Pierce, Act.Gather, Act.Gaze],
                2 => [Act.Weave, Act.Pull, Act.Inversion, Act.Tide, Act.Gaze, Act.Pull, Act.Gather, Act.Pierce],
                _ => [Act.Pull, Act.Inversion, Act.Gather, Act.Pull, Act.Weave, Act.Pierce, Act.Gaze, Act.Tide]
            };
        }
        int index = round++ % deck.Length;
        if (index == 0 && round > 1)
        {
            for (int i = deck.Length - 1; i > 0; --i)
            {
                int j = Main.rand.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
        }
        if (deck[index] == Move && index + 1 < deck.Length)
            (deck[index], deck[index + 1]) = (deck[index + 1], deck[index]);
        return deck[index];
    }

    private static Vector2 Lead(Player target, int ticks, float limit = 580)
    {
        Vector2 offset = target.velocity * ticks;
        return target.Center + offset.SafeNormalize(Vector2.Zero) * Math.Min(limit, offset.Length());
    }

    private static Vector2 Orbit(Player target, int facing, int step)
    {
        float angle = .38f + step * .89f;
        Vector2 offset = new(-facing * MathF.Cos(angle) * 410, -MathF.Sin(angle) * 296);
        Vector2 at = Lead(target, Pursuit);
        if (at.Y < (ForestMap.Sky + 18) * 16 && offset.Y < 0 ||
            at.Y > (ForestMap.Floor - 18) * 16 && offset.Y > 0)
            offset.Y *= -1;
        return Air(at + offset);
    }

    private Vector2 Intercept(Player target, int side)
    {
        if (target.velocity.LengthSquared() < 8 * 8)
            return Air(Lead(target, 24) + new Vector2(side * 425, Main.rand.Next(-275, 165)));

        // A flyer can cover a screen during the wind-up. Meet them ahead and slightly
        // off-axis, accounting for the time spent getting to the launch point itself.
        Vector2 forward = target.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 lateral = new(-forward.Y, forward.X);
        float advance = Math.Clamp(target.velocity.Length() * Warning + 120, 475, 1580);
        Vector2 at = target.Center + forward * advance + lateral * (side * 195);
        int travel = ApproachTime(Vector2.Distance(NPC.Center, at));
        travel = ApproachTime(Vector2.Distance(NPC.Center, at + target.velocity * travel));
        return Air(at + target.velocity * travel);
    }

    private void NextAttack(Player target)
    {
        if (round != 0)
            target = FindPlayer(NPC.target + 1);
        NPC.target = target.whoAmI;
        Act next = DrawAttack();
        int side = NPC.Center.X > target.Center.X ? -1 : 1;
        if (target.Center.X < (ForestMap.West + 35) * 16)
            side = 1;
        if (target.Center.X > (ForestMap.East - 35) * 16)
            side = -1;
        NPC.spriteDirection = -side;

        if (next == Act.Pull)
        {
            Vector2 at = Intercept(target, side);
            Begin(Act.Approach, at);
            if (round > 1 && !at.WithinRange(start, 1250))
                Eyes(0);
        }
        else if (next == Act.Inversion)
        {
            Vector2 middle = Vector2.Clamp(Lead(target, 45, 770),
                new Vector2(ForestMap.West * 16 + 850, ForestMap.Sky * 16 + 260),
                new Vector2(ForestMap.East * 16 - 850, ForestMap.Floor * 16 - 260));
            NPC.spriteDirection = target.velocity.X < 0 ? 1 : -1;
            Begin(next, middle);
            Shoot<ForestPassageRoots>(middle, Vector2.UnitX * NPC.spriteDirection, 46);
        }
        else
        {
            Begin(next, Orbit(target, NPC.spriteDirection, 0));
            AttackTick(target);
        }
    }

    private void LockPull(Player target)
    {
        Vector2 aim = Air(Lead(target, Warning + 12, 2020)) - NPC.Center;
        Vector2 dir = aim.SafeNormalize(Vector2.UnitX);
        Vector2 to = Air(NPC.Center + dir * Math.Clamp(aim.Length() + 325, 490, 1050));
        if (Vector2.DistanceSquared(to, NPC.Center) < 140 * 140)
            to = Air(NPC.Center - dir * 460);
        Begin(Act.Pull, to);
        if (Phase == 3)
            Thorns(0);
        else if (Phase == 2 && round > 2)
            Eyes(1);
    }

    private void AttackTick(Player target)
    {
        switch (Move)
        {
            case Act.Pull when round > 1 && Age == Turn:
                Vector2 normal = (end - start).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
                for (int i = 1; i <= 4; ++i)
                {
                    Vector2 from = Vector2.Lerp(start, end, i * .2f);
                    Leaf(from, from + normal * (i % 2 == 0 ? 560 : -560), 26);
                }
                break;
            case Act.Pierce when Age % WaveGap == 0 && Age / WaveGap <= 2:
                Thorns(Age / WaveGap);
                break;
            case Act.Gaze when Age % WaveGap == 0 && Age / WaveGap <= 2:
                Eyes(Age / WaveGap);
                break;
            case Act.Gather:
                if (Age == 0)
                    Leaves();
                if (Phase > 1 && Age == 42)
                    Thorns(0);
                break;
            case Act.Weave when Age == 0:
                ForestBud.Enclose(NPC, Lead(target, 12));
                break;
            case Act.Weave when Age == 56:
                Eyes(0);
                break;
            case Act.Tide:
                if (Age is 0 or 42)
                    Tide(Age != 0);
                if (Age is 15 or 78)
                    Thorns(Age == 15 ? 0 : 2);
                break;
            case Act.Inversion when Age == 78:
                if (Phase == 3)
                    Eyes(0);
                else if (!target.Center.WithinRange(end, 970))
                    Thorns(2);
                break;
        }
    }

    // Native hostile hits are doubled before difficulty, so 40/52/56 become 240/312/336 on Master.
    private void Shoot<T>(Vector2 at, Vector2 velocity, int strength, int delay = 0) where T : ModProjectile =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), at, velocity, ModContent.ProjectileType<T>(),
            strength, 0f, Main.myPlayer, NPC.whoAmI, Encounter, -delay);

    private static bool InPlay(Player player) => ForestWorld.Online(player) && ForestMap.InArena(player.Center);

    private void Thorns(int wave)
    {
        float angle = wave switch { 0 => -.62f, 1 => 1.21f, _ => .48f };
        Vector2 axis = (angle + Main.rand.NextFloat(-.28f, .28f)).ToRotationVector2();
        if (round % 2 != 0)
            axis.X *= -1;
        if (wave == 1 && round % 3 == 0)
            axis.Y *= -1;
        Vector2 normal = new(-axis.Y, axis.X);
        bool weave = Move == Act.Pierce && wave == 1;
        int delay = Phase switch { 1 => 44, 2 => 36, _ => 30 };
        Vector2? first = null;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!InPlay(p))
                continue;
            Vector2 mark = Lead(p, wave == 2 ? delay + 5 : 15, 930);
            if (first is { } other && mark.WithinRange(other, weave ? 575 : 165))
                continue;
            first ??= mark;
            if (weave)
            {
                Shoot<ForestThorn>(mark + normal * 215, axis, 52, delay);
                Shoot<ForestThorn>(mark - normal * 215, axis, 52, delay);
            }
            Shoot<ForestThorn>(mark, axis, 52, delay);
            if (Move == Act.Pierce && wave == 2 && Phase > 1)
                Shoot<ForestThorn>(mark, axis.RotatedBy(MathHelper.PiOver2), 52, delay + 9);
        }
    }

    private void Eyes(int wave)
    {
        int side = (round + wave) % 2 == 0 ? 1 : -1;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!InPlay(p))
                continue;
            Vector2 at = Air(Lead(p, 15) + new Vector2(side * (wave == 1 ? 480 : 240), wave == 1 ? 230 : -398));
            if (Move == Act.Inversion)
                at = new Vector2(p.Center.X + side * 115, p.Center.Y - 415);
            // The eye follows this player only until the server replaces its slot with a locked ray.
            Shoot<ForestEye>(at, new Vector2(p.whoAmI, ForestEye.Tracking), 56, Phase == 1 ? 58 : 50);
            side *= -1;
        }
    }

    private void Leaf(Vector2 from, Vector2 to, int delay) =>
        Shoot<ForestLeaf>(from, (to - from) / ForestLeaf.Travel, 40, delay);

    private void Leaves()
    {
        float first = Main.rand.NextFloat(MathHelper.TwoPi);
        int count = Phase == 1 ? 15 : 21;
        for (int i = 0; i < count; ++i)
        {
            float angle = first + MathHelper.TwoPi * i / count;
            Leaf(end + angle.ToRotationVector2() * (i % 2 == 0 ? 835 : 645), end, 57);
        }
        // Cover the outside flank of a fast flyer without stacking a second ring around close partners.
        foreach (Player p in Main.ActivePlayers)
        {
            if (!InPlay(p))
                continue;
            Vector2 mark = Lead(p, 61, 1150);
            if (mark.WithinRange(end, 565))
                continue;
            Vector2 axis = (mark - end).SafeNormalize(Vector2.UnitX);
            Vector2 side = new(-axis.Y, axis.X);
            for (int i = -2; i <= 2; ++i)
            {
                Vector2 from = mark + axis * 265 + side * (i * 144);
                Leaf(from, from + (end - from).SafeNormalize(Vector2.UnitY) * Math.Min(1040, Vector2.Distance(end, from)), 57);
            }
        }
    }

    private void Tide(bool second)
    {
        Vector2? previous = null;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!InPlay(p))
                continue;
            Vector2 mark = Lead(p, 46, 880);
            if (previous is { } other && mark.WithinRange(other, 970))
                continue;
            previous ??= mark;
            for (int i = -3; i <= 3; ++i)
            {
                float x = mark.X + (i + (second ? .5f : 0)) * 260;
                float y = Math.Min(ForestMap.WaterLine * 16 + 64, p.Center.Y + 500) + Math.Abs(i) * 24;
                Shoot<ForestTide>(new Vector2(x, y), new Vector2(second ? -1 : 1, -8.5f - (i % 2)), 0, 22);
            }
        }
    }
}
