using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

public abstract class HardmodeShot : BossShot
{
    // Always bind ai[0] to the boss, even when a limb is firing. Optional ai[2]
    // identifies the limb. Server checks object identity too, including slot 0.
    protected virtual bool UsesPart => false;
    protected NPC Part => (uint)Projectile.ai[2] < Main.maxNPCs ? Main.npc[(int)Projectile.ai[2]] : null;
    internal NPC DrawPart => Part;
    private NPC initialPart;
    protected override void CaptureSource()
    {
        if (UsesPart)
            initialPart = Part;
    }

    protected virtual bool Linked(NPC part) => true;
    protected sealed override bool EncounterActive => Fighting(Source) &&
        (!UsesPart || (Part is { active: true, life: > 0 } &&
            (Main.netMode == NetmodeID.MultiplayerClient || Part == initialPart) && Linked(Part)));

    internal static bool Fighting(NPC boss)
    {
        if (boss is not { active: true, life: > 0 })
            return false;
        switch (boss.type)
        {
            case NPCID.TheDestroyer:
            case NPCID.Retinazer:
            case NPCID.Spazmatism:
                if (Main.IsItDay() || boss.timeLeft <= 10)
                    return false;
                break;
            case NPCID.SkeletronPrime:
                if (boss.ai[1] >= 2 || Main.IsItDay())
                    return false;
                break;
            case NPCID.Golem:
                if (NPC.golemBoss != boss.whoAmI)
                    return false;
                break;
            case NPCID.CultistBoss:
                if (boss.ai[0] is -1 or 5 or 6)
                    return false;
                break;
            case NPCID.MoonLordCore:
                if (boss.ai[0] is not (0 or 1))
                    return false;
                break;
        }
        // Vanilla occasionally clears target to 255 for a dash or retarget.
        float range = boss.type switch
        {
            NPCID.Plantera => 4800,
            NPCID.CultistBoss => 5600,
            NPCID.Golem => 3000,
            _ => 6000
        };
        foreach (Player p in Main.ActivePlayers)
            if (!p.dead && !p.ghost && p.statLife > 0 && boss.DistanceSQ(p.Center) <= range * range)
                return true;
        return false;
    }
}

public abstract class WarningBeam : HardmodeShot
{
    protected override int Duration => 10;
    protected virtual float Width => 14;
    protected virtual float Sweep => 0;
    protected virtual Vector2 Start => Origin;
    protected virtual Vector2 Ray => Aim;
    protected override Vector2 PositionAt(int tick) => Start;
    private Vector2 End(float progress) => Start + Ray.RotatedBy((progress - .5f) * Sweep);
    private Vector2 Tip => End((Age - Warning - 1f) / (Duration - 1));
    internal Vector2 DrawStart => Start;
    internal Vector2 DrawTip => Tip;
    internal float DrawWidth => Width;
    internal Vector2 DrawEnd(float progress) => End(progress);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        return Valid && Live && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Start, Tip, Width, ref distance);
    }

    protected override void Draw()
    {
        if (!Live)
        {
            Line(Start, End(.5f), 4, Tint);
            Line(Start, End(.5f), 1, Color.White);
            if (Sweep != 0)
            {
                Line(Start, End(0), 3, Tint);
                Line(Start, End(1), 2, Tint * .8f);
            }
            Ring(Start, 8 + Warning - Age, 3, Tint);
            return;
        }
        Line(Start, Tip, Width, Tint);
        Line(Start, Tip, Width * .4f, Color.LightYellow);
    }
}

// A synchronized, zero-damage marker steers the real NPC. No second contact hitbox.
// Only the server can advance the marker past the telegraph.
public abstract class RushPath : HardmodeShot
{
    protected override int MasterDamage => 0;
    protected override int Duration => 24;
    protected override Color Tint => Color.Red;
    protected override int Preview => Duration;
    // Reach the original endpoint earlier and hold it until the same recovery
    // frame. In particular the fists must still meet when the clap activates.
    protected float Progress(int tick) => System.Math.Min(tick * BossRules.MoveSpeed, Duration);
    protected override Vector2 PositionAt(int tick) => Origin + Aim * Progress(tick);
    // The visual warning can wait for SyncProjectile. NPC contact cannot: a
    // newer SyncNPC may already show the boss moving away from its windup.
    internal bool Charging(NPC npc) => ElapsedAge <= Warning &&
        (Main.netMode != NetmodeID.MultiplayerClient || npc.DistanceSQ(Origin) <= 4);
    internal bool Controls(NPC npc) => Valid && (UsesPart ? Part : Source) == npc && ElapsedAge <= Warning + Duration;
    protected override void Draw()
    {
        if (!Live)
            for (int t = 0; t < Duration; t++)
                Line(PositionAt(t), PositionAt(t + 1), 5, Tint * .7f);
        base.Draw();
    }

    internal void Move(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        int tick = System.Math.Max(0, Age - Warning);
        npc.velocity = PositionAt(tick) - npc.Center;
        if (UsesPart)
            npc.noTileCollide = true;
        if (npc.type == NPCID.Plantera)
            NPC.plantBoss = npc.whoAmI;
        // Sync the stop after correcting to the origin, and sample curved fist motion.
        int arrival = (int)System.Math.Ceiling(Duration / BossRules.MoveSpeed);
        if (Age is 1 or 2 || tick == 1 || tick == arrival || tick == arrival + 1 ||
            tick == Duration || (UsesPart && tick > 0 && tick % 4 == 0))
            npc.netUpdate = true;
    }
}

public sealed class RushMovement : GlobalNPC
{
    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        npc.type is NPCID.TheDestroyer or NPCID.Plantera or NPCID.Spazmatism or
            NPCID.GolemFistLeft or NPCID.GolemFistRight && VanillaBossSystem.IsEnabled;

    private static RushPath PathFor(NPC npc)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is RushPath path && path.Controls(npc))
                return path;
        return null;
    }

    public override bool CanHitPlayer(NPC npc, Player target, ref int cooldownSlot) =>
        PathFor(npc)?.Charging(npc) != true;

    public override bool PreAI(NPC npc)
    {
        if (PathFor(npc) is not RushPath path)
            return true;
        // Suppress vanilla steering on both peers. Clients coast on SyncNPC velocity.
        path.Move(npc);
        return false;
    }
}
