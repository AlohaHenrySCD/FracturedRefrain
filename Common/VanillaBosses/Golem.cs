using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class GolemRework : GlobalNPC
{
    private ushort cycle;
    private byte perched, camper = byte.MaxValue;
    private bool airborne;
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        npc.type == NPCID.Golem && VanillaBossSystem.IsEnabled;
    public override void SetDefaults(NPC npc) => npc.lifeMax = BossRules.GolemLife;

    public override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
    {
        writer.Write(cycle);
        writer.Write(perched);
        writer.Write(camper);
        writer.Write(airborne);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader)
    {
        cycle = reader.ReadUInt16();
        perched = reader.ReadByte();
        camper = reader.ReadByte();
        airborne = reader.ReadBoolean();
    }

    private void CheckPerch(NPC npc)
    {
        // Check both players, even if the player on the floor holds aggro.
        Player candidate = null;
        foreach (Player p in Main.ActivePlayers)
        {
            Vector2 delta = p.Center - npc.Center;
            if (p.dead || p.ghost || p.statLife <= 0 || Math.Abs(delta.X) + Math.Abs(delta.Y) > 3000 ||
                BossRules.PerchTicks(0, delta.X, delta.Y) == 0)
                continue;
            candidate = p;
            if (p.whoAmI == camper)
                break;
        }
        byte next = (byte)(candidate?.whoAmI ?? byte.MaxValue);
        if (camper != next)
        {
            camper = next;
            perched = 0;
            npc.netUpdate = true;
        }
        if (candidate == null)
            return;
        Vector2 offset = candidate.Center - npc.Center;
        perched = (byte)BossRules.PerchTicks(perched, offset.X, offset.Y);
        if (perched < BossRules.PerchLimit)
            return;
        Vector2 origin = new(candidate.Center.X, npc.Bottom.Y);
        BossShot.Spawn<TempleColumn>(npc, origin, -Vector2.UnitY * (origin.Y - candidate.Center.Y + 480));
        perched = 0;
        npc.netUpdate = true;
    }

    public override void PostAI(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !VanillaBossSystem.IsEnabled ||
            !HardmodeShot.Fighting(npc) || !npc.HasValidTarget || !npc.HasPlayerTarget)
            return;
        CheckPerch(npc);
        Player target = Main.player[npc.target];
        if (++cycle == 360)
        {
            cycle = 0;
            npc.netUpdate = true;
        }
        if (cycle is 50 or 160 or 270)
        {
            NPC left = Find(NPCID.GolemFistLeft), right = Find(NPCID.GolemFistRight);
            Vector2 point = target.Center + target.velocity * 8;
            bool fromLeft = cycle != 160 && Swing(npc, left, point);
            bool fromRight = cycle != 50 && Swing(npc, right, point);
            if (fromLeft && fromRight)
                for (int i = -1; i <= 1; i += 2)
                    BossShot.Spawn<ClapWave>(npc, point, Vector2.UnitX * i * 11, left.whoAmI);
        }

        // P2 begins with the flying head. Sweep on takeoff, waves only on a real landing.
        if (npc.ai[0] == 1 && !airborne && npc.velocity.Y < 0 && Find(NPCID.GolemHeadFree) is NPC head)
        {
            airborne = true;
            BossShot.Spawn<TempleSweep>(npc, head.Center, head.DirectionTo(target.Center) * 1800, head.whoAmI);
            npc.netUpdate = true;
        }
        if (airborne && npc.ai[0] == 0 && npc.velocity.Y == 0)
        {
            airborne = false;
            for (int i = -1; i <= 1; i += 2)
                BossShot.Spawn<TempleQuake>(npc, npc.Bottom - Vector2.UnitY * 14, Vector2.UnitX * i * 12);
            npc.netUpdate = true;
        }
    }

    internal static NPC Find(int type)
    {
        foreach (NPC n in Main.ActiveNPCs)
            if (n.type == type && n.life > 0)
                return n;
        return null;
    }

    private static bool Swing(NPC npc, NPC fist, Vector2 point)
    {
        if (fist == null || fist.DistanceSQ(point) > 900 * 900)
            return false;
        fist.noTileCollide = true;
        fist.ai[0] = fist.ai[1] = 0;
        fist.netUpdate = true;
        BossShot.Spawn<TempleSwing>(npc, fist.Center, (point - fist.Center) / 24, fist.whoAmI);
        return true;
    }
}

public sealed class TempleSwing : RushPath
{
    protected override int SourceType => NPCID.Golem;
    protected override bool UsesPart => true;
    protected override Color Tint => Color.Orange;
    protected override bool Linked(NPC part) => part.type is NPCID.GolemFistLeft or NPCID.GolemFistRight;
    protected override Vector2 PositionAt(int tick) =>
        base.PositionAt(tick) + Vector2.UnitX * ((Part.type == NPCID.GolemFistLeft ? -120 : 120) *
            MathF.Sin(Progress(tick) * MathHelper.Pi / Duration));
}

public sealed class TempleColumn : WarningBeam
{
    protected override int SourceType => NPCID.Golem;
    protected override int MasterDamage => BossRules.Column;
    protected override Color Tint => Color.OrangeRed;
    protected override int Warning => 36;
    protected override int Duration => 22;
    protected override float Width => 44;
}

public sealed class TempleSweep : WarningBeam
{
    protected override int SourceType => NPCID.Golem;
    protected override int MasterDamage => BossRules.TempleBeam;
    protected override Color Tint => Color.OrangeRed;
    protected override int Warning => 39;
    protected override int Duration => 32;
    protected override float Sweep => .7f;
    protected override bool UsesPart => true;
    protected override bool Linked(NPC part) => part.type == NPCID.GolemHeadFree;
    protected override void Draw()
    {
        base.Draw();
        if (!Live)
            Line(Start, Start + Ray, 2, Color.Gold);
    }
}

public class TempleQuake : HardmodeShot
{
    protected override int SourceType => NPCID.Golem;
    protected override int MasterDamage => BossRules.Quake;
    protected override Color Tint => Color.Gold;
    protected override int Size => 26;
    protected override int Duration => 90;
    protected override int Preview => 52;
}

public sealed class ClapWave : TempleQuake
{
    private NPC right;
    protected override int Warning => 54; // 30 windup + 24 to converge
    protected override void CaptureSource()
    {
        base.CaptureSource();
        right = GolemRework.Find(NPCID.GolemFistRight);
    }
    protected override bool UsesPart => true;
    protected override bool Linked(NPC part) => part.type == NPCID.GolemFistLeft &&
        GolemRework.Find(NPCID.GolemFistRight) is NPC other &&
        (Main.netMode == NetmodeID.MultiplayerClient || right == other);
}
