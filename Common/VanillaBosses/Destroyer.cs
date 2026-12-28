using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class DestroyerRework : VanillaBossController
{
    internal static bool Segment(int type) =>
        type is NPCID.TheDestroyer or NPCID.TheDestroyerBody or NPCID.TheDestroyerTail;

    protected override bool Matches(int type) => Segment(type);
    protected override int BaseLife => BossRules.DestroyerLife;

    internal static NPC Head(NPC segment)
    {
        if (segment.type == NPCID.TheDestroyer)
            return segment;
        // ai[3] also carries the head slot on clients where realLife is not yet populated.
        int slot = segment.realLife >= 0 ? segment.realLife : (int)segment.ai[3];
        if ((uint)slot >= Main.maxNPCs || segment.ai[3] != slot)
            return null;
        NPC head = Main.npc[slot];
        return head is { active: true, life: > 0, type: NPCID.TheDestroyer } ? head : null;
    }

    public override bool PreAI(NPC npc)
    {
        if (npc.type == NPCID.TheDestroyerBody && Main.netMode != NetmodeID.MultiplayerClient &&
            Head(npc) != null)
            npc.localAI[0] = 0; // replace random body lasers only
        return true;
    }

    protected override void Tick(NPC npc, Player target)
    {
        if (npc.type != NPCID.TheDestroyer || !HardmodeShot.Fighting(npc))
            return;
        Timer++;
        if (Timer == ProbeSweep.LockTick)
        {
            // Pick the formation once, before individual probes can change rank.
            foreach (NPC probe in ProbeFormation.SelectVolley(this))
                Fire<ProbeSweep>(npc, probe.Center, probe.DirectionTo(target.Center) * 1400, probe.whoAmI);
        }
        if (Timer is 60 or 84 or 180 or 204)
        {
            int offset = Timer is 60 or 180 ? 0 : 5;
            int index = 0, fired = 0;
            foreach (NPC body in Main.ActiveNPCs)
            {
                if (body.type != NPCID.TheDestroyerBody || Head(body) != npc ||
                    body.ai[2] != 0 || index++ % 10 != offset || body.DistanceSQ(target.Center) > 1400 * 1400)
                    continue;
                Fire<SegmentLaser>(npc, body.Center, body.DirectionTo(target.Center) * 1650, body.whoAmI);
                if (++fired == 3)
                    break;
            }
        }
        if (Timer >= 270 && Step == 0 && npc.Center.Y > target.Center.Y + 120 &&
            Collision.SolidCollision(npc.position, npc.width, npc.height))
        {
            Fire<DrillRush>(npc, npc.Center, npc.DirectionTo(target.Center) * 23);
            Step = 1;
        }
        if (Timer >= 390)
        {
            Timer = Step = 0;
            npc.netUpdate = true;
        }
    }

    internal int Round => Timer;
}

public sealed class ProbeFormation : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private NPC head;
    private DestroyerRework owner;
    internal ProbeSweep Warning { private get; set; }
    private const int FormationSize = 4;
    private static bool Member(NPC npc, DestroyerRework controller) =>
        npc is { active: true, life: > 0, type: NPCID.Probe } &&
        npc.TryGetGlobalNPC(out ProbeFormation probe) && probe.owner == controller;

    internal static IEnumerable<NPC> SelectVolley(DestroyerRework controller)
    {
        int count = 0;
        for (int slot = 0; slot < Main.maxNPCs; slot++)
        {
            NPC probe = Main.npc[slot];
            if (!Member(probe, controller))
                continue;
            yield return probe;
            if (++count == FormationSize)
                yield break;
        }
    }

    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        npc.type == NPCID.Probe && VanillaBossSystem.IsEnabled;

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && source is EntitySource_Parent { Entity: NPC parent }
            && DestroyerRework.Segment(parent.type))
        {
            head = DestroyerRework.Head(parent);
            head?.TryGetGlobalNPC(out owner);
        }
    }

    public override bool PreAI(NPC npc)
    {
        // Once locked, only an actual warning can hold a probe on either peer.
        // Do not promote a replacement or evict a survivor when NPC slots change.
        if (Warning?.Holds(npc) == true)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                npc.localAI[0] = 0;
                npc.velocity = Vector2.Zero;
            }
            return false;
        }
        Warning = null;
        if (Main.netMode == NetmodeID.MultiplayerClient || owner == null ||
            owner.Round is >= ProbeSweep.LockTick and <= ProbeSweep.EndTick ||
            !HardmodeShot.Fighting(head) || !head.HasValidTarget || !head.HasPlayerTarget ||
            !head.TryGetGlobalNPC(out DestroyerRework controller) || controller != owner)
            return true;

        int rank = 0;
        foreach (NPC other in Main.ActiveNPCs)
        {
            if (other.whoAmI >= npc.whoAmI)
                break;
            if (Member(other, owner))
                rank++;
            if (rank >= FormationSize)
                return true;
        }
        npc.localAI[0] = 0;
        int tick = owner.Round;
        if (tick < 100 || tick >= ProbeSweep.LockTick)
            return true;

        Vector2 focus = Main.player[head.target].Center;
        Vector2 point = focus + new Vector2((rank - 1.5f) * 160, -340);
        npc.velocity = Vector2.Lerp(npc.velocity, (point - npc.Center) * .08f, .2f);
        if (npc.velocity.LengthSquared() > 16 * 16)
            npc.velocity = npc.velocity.SafeNormalize(Vector2.UnitY) * 16;
        if (tick % 12 == 0)
            npc.netUpdate = true;
        return false;
    }
}

// Hit modifiers run on the attacking peer. Include finite penetration's last
// hit and area explosions, even if penetrate has already fallen to one.
public sealed class DestroyerPiercing : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private ConditionalWeakTable<DestroyerRework, PierceHistory> hits;
    public override bool AppliesToEntity(Projectile projectile, bool lateInstantiation) =>
        lateInstantiation && projectile.friendly && VanillaBossSystem.IsEnabled;

    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!DestroyerRework.Segment(target.type) || DestroyerRework.Head(target) is not NPC head ||
            !head.TryGetGlobalNPC(out DestroyerRework owner) || !target.TryGetGlobalNPC(out DestroyerRework segment))
            return;
        // SyncNPC may reuse the NPC object. Its globals are fresh per spawn.
        hits ??= new();
        modifiers.FinalDamage *= hits.GetOrCreateValue(owner).Record(segment, Main.GameUpdateCount, true);
    }
}

public sealed class SegmentLaser : WarningBeam
{
    protected override int SourceType => NPCID.TheDestroyer;
    protected override int MasterDamage => BossRules.Laser;
    protected override Color Tint => Color.Red;
    protected override bool UsesPart => true;
    protected override bool Linked(NPC part) =>
        part.type == NPCID.TheDestroyerBody && DestroyerRework.Head(part) == Source;
}

public sealed class ProbeSweep : WarningBeam
{
    internal const int LockTick = 154, Windup = 36, EndTick = LockTick + Windup;
    private ProbeFormation lockedProbe;
    private DestroyerRework lockedHead;

    protected override void CaptureSource()
    {
        base.CaptureSource();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Bind();
        if (Valid)
        {
            Part.velocity = Vector2.Zero;
            Part.localAI[0] = 0;
            Part.netUpdate = true;
        }
    }

    // SyncNPC may recycle the object as well as its slot. Pin both per-spawn
    // globals when the warning arrives, and never rebind on the launch update.
    protected override void OnSync() => Bind();

    private void Bind()
    {
        if (lockedProbe != null || (uint)Projectile.ai[0] >= Main.maxNPCs ||
            Source is not { active: true, life: > 0, type: NPCID.TheDestroyer } ||
            Part is not { active: true, life: > 0, type: NPCID.Probe } part ||
            !Source.TryGetGlobalNPC(out DestroyerRework head) || !part.TryGetGlobalNPC(out ProbeFormation probe))
            return;
        lockedHead = head;
        lockedProbe = probe;
        // A first sync during the live beam must not replace a newer warning.
        if (ElapsedAge <= Warning)
            probe.Warning = this;
    }

    internal bool Holds(NPC probe) => Projectile.active && Projectile.ModProjectile == this &&
        Part == probe && Valid && ElapsedAge <= Warning;
    protected override int SourceType => NPCID.TheDestroyer;
    protected override int Warning => Windup;
    protected override int Duration => 24;
    protected override int MasterDamage => BossRules.Probe;
    protected override Color Tint => Color.Red;
    protected override float Sweep => .35f;
    protected override bool UsesPart => true;
    protected override bool Linked(NPC part)
    {
        // Joining clients can receive the projectile before the NPCs.
        if (lockedProbe == null)
            Bind();
        return part.type == NPCID.Probe && part.TryGetGlobalNPC(out ProbeFormation probe) &&
            probe == lockedProbe && Source.TryGetGlobalNPC(out DestroyerRework head) && head == lockedHead;
    }
}

public sealed class DrillRush : RushPath
{
    protected override int SourceType => NPCID.TheDestroyer;
    protected override int Warning => 36;
    protected override int Duration => 32;
}
