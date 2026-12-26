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
                1 => [Act.Pull, Act.Gaze, Act.Sweep, Act.Pierce, Act.Gather],
                2 => [Act.Weave, Act.Inversion, Act.Tide, Act.Pull, Act.Gather, Act.Gaze, Act.Sweep, Act.Pierce, Act.Pull],
                _ => [Act.Inversion, Act.Pull, Act.Sweep, Act.Gather, Act.Pull, Act.Weave, Act.Pierce, Act.Gaze, Act.Tide]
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

    internal static Vector2 Lead(Player target, int ticks, float limit = 580)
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
            Begin(Act.Approach, Intercept(target, side));
        }
        else if (next == Act.Inversion)
        {
            // Put the marked player in a bend, even if they were ascending
            // when the passage appeared. Never project them into a trunk.
            float x = Math.Clamp(Lead(target, 33, 620).X, ForestMap.West * 16 + 850, ForestMap.East * 16 - 850);
            float bend = ForestPassageRoots.Point(Vector2.Zero, target.Center.X - x).Y;
            Vector2 middle = new(x, Math.Clamp(target.Center.Y - bend, ForestMap.Sky * 16 + 190, ForestMap.Floor * 16 - 190));
            NPC.spriteDirection = target.velocity.X < 0 ? 1 : -1;
            Begin(next, middle);
            Shoot<ForestPassageRoots>(middle, Vector2.UnitX * NPC.spriteDirection, 46, 1);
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
                    Leaf(from, from + normal * (i % 2 == 0 ? 620 : -620), 24);
                }
                break;
            case Act.Pierce when Age % WaveGap == 0 && Age / WaveGap <= 2:
                Thorns(Age / WaveGap);
                break;
            case Act.Gaze when Age % WaveGap == 0 && Age / WaveGap <= 2:
                Eyes(Age / WaveGap);
                break;
            case Act.Sweep when Age % GateGap == 0 && Age / GateGap <= LastGate:
                Gates(Age / GateGap);
                break;
            case Act.Gather:
                if (Age == 0)
                    Leaves();
                if (Phase > 1 && Age == 9)
                    Thorns(0);
                if (Age == 31)
                    Gates(0, end);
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
                if (Age is 12 or 80)
                    Thorns(Age == 12 ? 0 : 2);
                break;
            case Act.Inversion:
                // Wait until a standard broom has cleared the passage as well.
                // The gate still finishes before the next attack starts.
                if (Age == 84)
                    Gates(0, end);
                if (Phase == 3 && Age == 86)
                    Eyes(0);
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
        if (Move == Act.Pull && Math.Abs(Vector2.Dot((end - start).SafeNormalize(Vector2.UnitX), axis)) > .8f)
            axis = new Vector2(-axis.Y, axis.X);
        Vector2 normal = new(-axis.Y, axis.X);
        bool weave = Move == Act.Pierce && wave == 1;
        int delay = ThornDelay;
        Vector2? first = null;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!InPlay(p))
                continue;
            int advance = wave switch { 2 => delay + 10, 1 => delay - 2, _ => 14 };
            Vector2 mark = Lead(p, advance, 1970);
            if (first is { } other && Math.Abs(Vector2.Dot(mark - other, normal)) < (weave ? 563 : 140)
                && Math.Abs(Vector2.Dot(mark - other, axis)) < 1070)
                continue;
            first ??= mark;
            if (weave)
            {
                Shoot<ForestThorn>(mark + normal * 205, axis, 52, delay);
                Shoot<ForestThorn>(mark - normal * 205, axis, 52, delay);
            }
            Shoot<ForestThorn>(mark, axis, 52, delay);
            if (Move == Act.Pierce && wave == 2 && Phase > 1)
                Shoot<ForestThorn>(mark, axis.RotatedBy(MathHelper.PiOver2), 52, delay + 9);
        }
    }

    private void Eyes(int wave)
    {
        int side = (round + wave) % 2 == 0 ? 1 : -1;
        bool lead = Move == Act.Gaze && (wave == 1 || Phase == 3 && wave == 0);
        foreach (Player p in Main.ActivePlayers)
        {
            if (!InPlay(p))
                continue;
            Vector2 at = Air(Lead(p, lead ? 34 : 16, 1200) + new Vector2(side * (wave == 1 ? 430 : 240),
                wave == 1 ? 290 : -398));
            if (Move == Act.Inversion)
            {
                if (OutsidePassage(p, end))
                    continue;
                at = new Vector2(p.Center.X + side * 96, end.Y - 535);
            }
            // The eye follows this player only until the server replaces its slot with a locked ray.
            Shoot<ForestEye>(at, new Vector2(p.whoAmI, lead ? ForestEye.Leading : ForestEye.Tracking), 56, EyeDelay);
            side *= -1;
        }
    }

    private static bool OutsidePassage(Player p, Vector2 at)
    {
        float x = p.Center.X - at.X;
        return Math.Abs(x) > 1220 || Math.Abs(p.Center.Y - ForestPassageRoots.Point(at, x).Y) > 500;
    }

    private readonly record struct GateAim(Vector2 Mark, Vector2 Forward, Vector2 Gap, Vector2 Velocity)
    {
        public bool SharesLane(GateAim other) =>
            ForestGate.CrossesLane(Forward, other.Gap - Gap, other.Velocity) ||
            ForestGate.CrossesLane(other.Forward, Gap - other.Gap, Velocity);
    }

    private static Vector2 GateOpening(Vector2 mark, Vector2 offset)
    {
        Vector2 min = new(ForestMap.West * 16 + 128, ForestMap.Sky * 16 + 148);
        Vector2 max = new(ForestMap.East * 16 - 128, ForestMap.Floor * 16 - 148);
        Vector2 gap = mark + offset;
        if (gap.X < min.X || gap.Y < min.Y || gap.X > max.X || gap.Y > max.Y)
            gap = mark - offset;
        return Vector2.Clamp(gap, min, max);
    }

    private static (GateAim? First, GateAim Last) PairGates(GateAim a, GateAim b, int side, Vector2 playerSize)
    {
        if (!a.SharesLane(b))
            return (a, b);

        // Both players can reach a shared opening about 250px to either side.
        // Beyond that, put the openings on the outside and check both routes again.
        const float reach = 250;
        Vector2 heading = (a.Forward + b.Forward).SafeNormalize(new(-b.Forward.Y, b.Forward.X));
        Vector2 axis = new(-heading.Y, heading.X);
        Vector2 separation = b.Mark - a.Mark;
        float across = Vector2.Dot(separation, axis);
        if (Math.Abs(across) > 2 * reach)
        {
            float clearance = Math.Max(ForestGate.LaneClearance(axis, a.Velocity), ForestGate.LaneClearance(axis, b.Velocity));
            float shift = Math.Clamp((clearance + 48 - Math.Abs(across)) * .5f, 185, 270);
            Vector2 offset = axis * (Math.Sign(across) * shift);
            GateAim left = a with { Forward = heading, Gap = GateOpening(a.Mark, -offset) };
            GateAim right = b with { Forward = heading, Gap = GateOpening(b.Mark, offset) };
            if (!left.SharesLane(right))
                return (left, right);

            // A boundary can block the outside lane. Sweep across the pair instead.
            heading = across * Vector2.Dot(separation, heading) < 0 ? -axis : axis;
            axis = new Vector2(-heading.Y, heading.X);
        }

        // The front player crosses earlier by the same amount as the trailing
        // player crosses later. Aim between those two positions.
        Vector2 average = (a.Velocity + b.Velocity) * .5f;
        float closing = Math.Max(1, ForestGate.Speed + Vector2.Dot(average, heading));
        float delta = Math.Clamp(Vector2.Dot(separation, heading) / (2 * closing), -ForestGate.Crossing, ForestGate.Crossing);
        Vector2 middle = (a.Mark + b.Mark + (a.Velocity - b.Velocity) * delta) * .5f;
        across = Vector2.Dot(separation - 2 * delta * average, axis);

        // If they already fit through the middle, make both move. Favour the
        // leading player when the two crossings are far apart in time.
        float body = Math.Abs(axis.X) * playerSize.X + Math.Abs(axis.Y) * playerSize.Y;
        float step = 2 * ForestGate.Opening - body + 4;
        if (a.Velocity.LengthSquared() < 49 && b.Velocity.LengthSquared() < 49)
            side = 1; // The heading itself alternates for slow players.
        if (Math.Abs(delta) > 8 && Math.Abs(across) > ForestGate.Opening)
            side = Math.Sign(delta * across);
        Vector2 gap = GateOpening(middle, Math.Abs(across) < step ? axis * (side * step) : Vector2.Zero);
        return (null, new GateAim(middle, heading, gap, average));
    }

    private void Gates(int wave, Vector2? arena = null)
    {
        // A gate catching an escapee must not sweep back through a partner
        // who stayed in the passage or between the returning leaves.
        void Fire(GateAim aim)
        {
            if (arena is { } origin)
            {
                Vector2 protectedArea = Move == Act.Inversion ? new(1200, 540) : new(835);
                Vector2 span = ForestGate.SweepExtent(aim.Forward) + protectedArea;
                if (Math.Abs(aim.Gap.X - origin.X) < span.X && Math.Abs(aim.Gap.Y - origin.Y) < span.Y)
                    return;
            }
            Shoot<ForestGate>(aim.Gap, -aim.Forward, 48, GateDelay);
        }

        int side = (round + wave) % 2 == 0 ? 1 : -1;
        GateAim? pending = null;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!InPlay(p))
                continue;
            if (arena is { } center && (Move == Act.Inversion
                ? !OutsidePassage(p, center)
                : p.Center.WithinRange(center, 960)))
                continue;

            bool fast = p.velocity.LengthSquared() >= 49;
            Vector2 forward = fast ? p.velocity.SafeNormalize(Vector2.UnitX) : new Vector2(side, 0);
            Vector2 lateral = fast ? new(-forward.Y, forward.X) : Vector2.UnitY;
            Vector2 mark = Lead(p, GateDelay + ForestGate.Crossing, 2240);
            GateAim aim = new(mark, forward, GateOpening(mark, lateral * (side * 185)), p.velocity);
            if (pending is { } first)
            {
                var pair = PairGates(first, aim, side, p.Size);
                if (pair.First is { } separate)
                    Fire(separate);
                aim = pair.Last;
            }
            pending = aim;
        }
        if (pending is { } last)
            Fire(last);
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
            Vector2 mark = Lead(p, 65, 1960);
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
