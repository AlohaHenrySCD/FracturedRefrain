using System;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverHoldout
{
    // Owner only. Keep all original contacts out of the return hits, even after a thread breaks.
    private readonly (int Slot, int Root)[] comboTargets = new (int, int)[Capacity];

    // Distance to the near side of the actual hitbox, independent of target center or sprite size.
    private static float Entry(NPC npc, Vector2 start, Vector2 direction, int padding = 0)
    {
        Rectangle box = npc.Hitbox;
        box.Inflate(padding, padding);
        Ray ray = new(new Vector3(start, 0f), new Vector3(direction, 0f));
        BoundingBox bounds = new(new Vector3(box.Left, box.Top, -1f), new Vector3(box.Right, box.Bottom, 1f));
        return ray.Intersects(bounds) ?? float.PositiveInfinity;
    }

    private bool IsPrecision(int i)
    {
        Vector2 origin = Owner.MountedCenter;
        float distance = Entry(stitches[i].Target, origin, Aim);
        return distance >= PrecisionStart && distance <= Reach && Visible(origin, origin + Aim * distance);
    }

    private bool InSweep(NPC npc)
    {
        Vector2 origin = Owner.MountedCenter;
        Vector2 closest = npc.Hitbox.ClosestPointInRect(origin);
        Vector2 delta = closest - origin;
        if (delta.LengthSquared() > Reach * Reach)
            return false;
        if (Vector2.Dot(Aim, delta) >= delta.Length() * MathF.Cos(HalfAngle) && Visible(origin, closest))
            return true;

        // Large hitboxes can cross a blade even if the point nearest the player lies outside the fan.
        return Crosses(Aim) || Crosses(Aim.RotatedBy(-HalfAngle)) || Crosses(Aim.RotatedBy(HalfAngle));

        bool Crosses(Vector2 direction)
        {
            float distance = Entry(npc, origin, direction);
            return distance <= Reach && Visible(origin, origin + direction * distance);
        }
    }

    private void FreezeThread()
    {
        // Repeated knots preserve the stitch count. Their zero-length segments deal no return hits.
        returnPath[0] = Mouth;
        returnCount = stitchCount == 0 ? 0 : stitchCount + 1;
        int previous = -1;
        for (int i = 0; i < stitchCount; i++)
        {
            int root = StitchRoot(i);
            comboTargets[i] = (stitches[i].Target.whoAmI, root);
            returnPath[i + 1] = root == previous ? returnPath[i] : StitchPoint(i);
            previous = root;
        }

        Projectile.netUpdate = true;
    }

    private void Cut()
    {
        if (Combo && ActionFrame == CutFrame)
            FreezeThread();
        bool finisher = Combo && ActionFrame == ComboFinalFrame;
        int beat = (ActionFrame - CutFrame) / ComboInterval;
        int bladePercent = !Combo ? (ActionFrame == FirstSlashFrame ? 160 : 190) : beat switch
        {
            0 => 115,
            1 => 135,
            2 => 150,
            3 => 170,
            _ => 285
        };
        int damage = Owner.GetWeaponDamage(Owner.HeldItem);
        // Scale from the unrounded blade percentage. Precision adds 20%, each thread deals 60%.
        int bladeDamage = damage * bladePercent / 100;
        int precisionDamage = damage * (bladePercent * 6 / 5) / 100;
        Span<bool> swept = stackalloc bool[Main.maxNPCs];
        swept.Clear();

        // Pick both return contacts before the last cut can move, split or kill anything.
        NPC first = null, second = null;
        if (finisher && returnCount > 1 && ReturnPathClear())
        {
            Span<bool> excluded = stackalloc bool[Main.maxNPCs];
            excluded.Clear();
            foreach (var target in comboTargets.AsSpan(0, returnCount - 1))
                excluded[target.Slot] = excluded[target.Root] = true;
            for (int i = 0; i < stitchCount; i++)
                excluded[StitchRoot(i)] = true;
            first = NextReturnTarget(excluded);
            if (first != null)
            {
                excluded[Root(first)] = true;
                second = NextReturnTarget(excluded);
            }
        }

        // Give the aimed segment priority over another segment of the same worm.
        for (int i = 0; i < stitchCount; i++)
        {
            int root = StitchRoot(i);
            if (swept[root] || !IsPrecision(i))
                continue;
            swept[root] = true;
            DawnweaverStrike.Hit(Owner, stitches[i].Target, precisionDamage, melee: true);
        }
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!Valid(npc) || !InSweep(npc))
                continue;
            int root = Root(npc);
            if (swept[root])
                continue;
            swept[root] = true;
            DawnweaverStrike.Hit(Owner, npc, bladeDamage, melee: true);
        }

        // Both twin slashes can score precision hits without cutting any thread.
        if (!Combo)
            return;
        int stitchDamage = damage * (bladePercent * 3 / 5) / 100;
        for (int i = 0; i < stitchCount; i++)
            DawnweaverStrike.Hit(Owner, stitches[i].Target, stitchDamage);
        if (!finisher)
            return;

        int returnDamage = damage * 2;
        if (first != null)
            DawnweaverStrike.Hit(Owner, first, returnDamage);
        if (second != null)
            DawnweaverStrike.Hit(Owner, second, returnDamage);

        stitchCount = 0;
        Projectile.netUpdate = true;
    }

    private bool ReturnPathClear()
    {
        if (!Visible(Owner.MountedCenter, returnPath[0]))
            return false;
        for (int i = 1; i < returnCount; i++)
            if (returnPath[i] != returnPath[i - 1] && !Visible(returnPath[i - 1], returnPath[i]))
                return false;
        return true;
    }

    private NPC NextReturnTarget(ReadOnlySpan<bool> excluded)
    {
        for (int i = returnCount - 1; i > 0; i--)
        {
            Vector2 start = returnPath[i];
            Vector2 delta = returnPath[i - 1] - start;
            float nearest = delta.Length();
            if (nearest < 0.01f)
                continue;
            Vector2 direction = delta / nearest;
            NPC best = null;
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!Valid(npc) || excluded[Root(npc)])
                    continue;
                float distance = Entry(npc, start, direction);
                if (distance > nearest)
                    continue;
                best = npc;
                nearest = distance;
            }
            if (best != null)
                return best;
        }
        return null;
    }
}
