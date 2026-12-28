using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class WallRework : VanillaBossController
{
    protected override bool Matches(int type) => type is NPCID.WallofFlesh or NPCID.WallofFleshEye;
    protected override int BaseLife => BossRules.WallLife;
    protected override int? BaseDefense => 10; // Vanilla adds six to both parts in Expert/Master.

    public override bool PreAI(NPC npc)
    {
        // Leave movement, targeting, life sharing and despawn to vanilla. Prevent
        // the independent laser timer from starting a second volley.
        if (npc.type == NPCID.WallofFleshEye && Main.netMode != NetmodeID.MultiplayerClient &&
            VanillaBossSystem.IsEnabled && TryMouth(out _))
            npc.localAI[1] = npc.localAI[2] = 0;
        return true;
    }

    private static bool TryMouth(out NPC mouth)
    {
        int slot = Main.wofNPCIndex;
        mouth = (uint)slot < Main.maxNPCs ? Main.npc[slot] : null;
        return mouth is { active: true, type: NPCID.WallofFlesh, life: > 0 };
    }

    internal static bool Engaged(NPC source)
    {
        if (!TryMouth(out NPC mouth) || !mouth.HasPlayerTarget)
            return false;
        // Vanilla retargets living Horrified players before starting the 180-tick retreat.
        Player target = Main.player[mouth.target];
        int owner = source.type == NPCID.WallofFleshEye ? source.realLife : source.whoAmI;
        return BossRules.WallEngaged(owner, mouth.whoAmI, mouth.localAI[1], mouth.HasValidTarget,
            target.gross, mouth.DistanceSQ(target.Center));
    }

    protected override void Tick(NPC npc, Player target)
    {
        if (npc.type == NPCID.WallofFleshEye)
        {
            if (TryMouth(out NPC mouth) && npc.realLife == mouth.whoAmI && npc.lifeMax != mouth.lifeMax)
            {
                npc.lifeMax = mouth.lifeMax;
                npc.netUpdate = true;
            }
            return;
        }

        if (!Engaged(npc))
            return;
        bool scorched = BossRules.BelowHalf(npc.life, npc.lifeMax);
        bool ahead = (target.Center.X - npc.Center.X) * npc.direction > 0;
        Timer++;
        if (scorched && ahead && BossRules.SlagDue(Step, Timer))
        {
            // After the second and fourth volleys. Keep the whole row low enough to clear in one jump.
            for (int i = 0; i < 4; i++)
            {
                Vector2 origin = new(BossRules.WallFront(npc.Center.X, npc.width, npc.direction, i), target.Bottom.Y - 13);
                Fire<SlagWave>(npc, origin, new Vector2(10 * npc.direction, 0), i);
            }
            npc.netUpdate = true;
        }
        if (Timer < BossRules.VolleyPeriod)
            return;
        Timer = 0;
        if (scorched && Main.expertMode && Main.rand.NextBool(3))
            RefillHungry(npc);
        if (!ahead)
            return;

        foreach (NPC eye in Main.ActiveNPCs)
        {
            if (eye.type != NPCID.WallofFleshEye || eye.realLife != npc.whoAmI)
                continue;
            if (Step == 4)
                Fire<WallSweep>(eye, target.Center, Vector2.Zero);
            else if ((eye.ai[0] > 0) == (Step % 2 == 0))
            {
                Vector2 velocity = eye.DirectionTo(target.Center) * 10;
                Vector2 origin = new(BossRules.WallFront(eye.Center.X, eye.width, npc.direction, 0), eye.Center.Y);
                for (int i = -1; i <= 1; i++)
                    Fire<WallVolley>(eye, origin, velocity.RotatedBy(.13f * i));
            }
        }
        Step = BossRules.NextRound(Step);
    }

    private static void RefillHungry(NPC mouth)
    {
        // Supplement vanilla's random regeneration without exceeding its ten-Hungry refill cap.
        int occupied = 0, count = 0;
        foreach (NPC part in Main.ActiveNPCs)
        {
            if (part.type != NPCID.TheHungry)
                continue;
            if (++count >= 10)
                return;
            int slot = (int)MathF.Round((part.ai[0] + .05f) * 10);
            if ((uint)slot < 10)
                occupied |= 1 << slot;
        }
        int first = Main.rand.Next(10);
        for (int i = 0; i < 10; i++)
        {
            int slot = (first + i) % 10;
            if ((occupied & (1 << slot)) != 0)
                continue;
            int index = NPC.NewNPC(mouth.GetSource_FromAI(), (int)mouth.Center.X, (int)mouth.Center.Y,
                NPCID.TheHungry, ai0: slot * .1f - .05f);
            if (index < Main.maxNPCs)
                Main.npc[index].netUpdate = true;
            break;
        }
    }
}

public abstract class WallShot : BossShot
{
    protected sealed override bool EncounterActive => WallRework.Engaged(Source);
}

public abstract class AdvancingWallShot : WallShot
{
    // Eye AI copies the mouth's X position, but not its velocity.
    private NPC Mouth => Main.npc[Main.wofNPCIndex];
    private Vector2 Front => new(
        BossRules.WallFront(Source.Center.X, Source.width, Mouth.direction, (int)Projectile.ai[2]),
        SourceType == NPCID.WallofFleshEye ? Source.Center.Y : Origin.Y);
    private Vector2 LaunchVelocity => new(
        BossRules.WallShotSpeed(Aim.X, Mouth.velocity.X, Mouth.direction), Aim.Y);

    protected sealed override void OnLaunch()
    {
        // Reuse the launch packet's existing Origin and velocity for late joiners too.
        Origin = Front;
        Projectile.velocity = LaunchVelocity;
    }

    protected override Vector2 FlightAt(float tick) =>
        Live ? base.FlightAt(tick) : Front + LaunchVelocity * tick;
}

public sealed class WallVolley : AdvancingWallShot
{
    protected override int SourceType => NPCID.WallofFleshEye;
    protected override int MasterDamage => BossRules.Volley;
    protected override Color Tint => Color.OrangeRed;
    protected override int Duration => 155;
}

public sealed class SlagWave : AdvancingWallShot
{
    protected override int SourceType => NPCID.WallofFlesh;
    protected override int MasterDamage => BossRules.Slag;
    protected override Color Tint => Color.Orange;
    protected override int Size => 20;
    protected override int Duration => 165;
    protected override Vector2 FlightAt(float tick) =>
        base.FlightAt(tick) - Vector2.UnitY * (12 * MathF.Abs(MathF.Sin(tick * .1f + Projectile.ai[2] * .6f)));
}
