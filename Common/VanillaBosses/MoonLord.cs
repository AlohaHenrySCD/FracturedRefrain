using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

// Operate only on an existing core. Vanilla owns arrival, teleports, death and loot.
public sealed class MoonLordRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.MoonLordCore;
    protected override int BaseLife => BossRules.CoreLife;

    protected override void Tick(NPC npc, Player target)
    {
        if (npc.ai[0] != 1)
        {
            Timer = Step = 0;
            return;
        }
        int eyes = 0;
        foreach (NPC eye in Main.ActiveNPCs)
            if (eye.type == NPCID.MoonLordFreeEye && eye.ai[3] == npc.whoAmI)
                eyes++;
        if (eyes < 3)
        {
            Timer = Step = 0;
            return;
        }

        // Keep the eyes' original offsets. On a common beat, trim only idle
        // frames, never skip an emission frame or interrupt a live deathray.
        if (Main.GameUpdateCount % 60 == 0)
        {
            foreach (NPC eye in Main.ActiveNPCs)
            {
                if (eye.type != NPCID.MoonLordFreeEye || eye.ai[3] != npc.whoAmI || eye.ai[0] != 0)
                    continue;
                int remaining = MoonEye.Remaining(eye);
                if (remaining <= 1)
                    continue;
                eye.ai[1] += Math.Min(18, remaining - 1);
                eye.netUpdate = true;
            }
        }
        float dx = target.Center.X - npc.Center.X;
        byte side = (byte)(dx < 0 ? 1 : 2);
        if (Math.Abs(dx) < 1100 || Math.Sign(dx) * target.velocity.X < 4)
        {
            Timer = Step = 0;
            return;
        }
        if (Step != side)
        {
            Step = side;
            Timer = 0;
        }
        if (Timer < 60 && ++Timer == 60)
            npc.netUpdate = true;
        if (Timer == 60)
        {
            npc.velocity = Vector2.Lerp(npc.velocity, npc.DirectionTo(target.Center) * 24, .1f);
            if (Main.GameUpdateCount % 10 == 0)
                npc.netUpdate = true;
        }
    }
}

public sealed class MoonEye : GlobalNPC
{
    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        npc.type is NPCID.MoonLordHead or NPCID.MoonLordFreeEye && VanillaBossSystem.IsEnabled;

    internal static int Remaining(NPC eye)
    {
        int tick = (int)eye.ai[1];
        for (int i = 0; i < NPC.MoonLordAttacksArray2.GetLength(1); i++)
        {
            int length = NPC.MoonLordAttacksArray2[1, i];
            if (tick < length)
                return length - tick;
            tick -= length;
        }
        return 0;
    }

    internal static int AttackTick(NPC eye, NPC core)
    {
        bool free = eye.type == NPCID.MoonLordFreeEye;
        int tick = (int)eye.ai[1], pattern = (int)core.ai[2];
        if (!free && (uint)pattern >= NPC.MoonLordAttacksArray.GetLength(0))
            return -1;
        int count = free ? NPC.MoonLordAttacksArray2.GetLength(1) : NPC.MoonLordAttacksArray.GetLength(3);
        for (int i = 0; i < count; i++)
        {
            int length = free ? NPC.MoonLordAttacksArray2[1, i] : NPC.MoonLordAttacksArray[pattern, 2, 1, i];
            if (tick < length)
                return tick;
            tick -= length;
        }
        return -1;
    }

    public override void PostAI(NPC eye)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)eye.ai[3] >= Main.maxNPCs ||
            eye.ai[0] != (eye.type == NPCID.MoonLordHead ? 1 : 4))
            return;
        NPC core = Main.npc[(int)eye.ai[3]];
        if (core.type == NPCID.MoonLordCore && HardmodeShot.Fighting(core) && AttackTick(eye, core) == 144)
            BossShot.Spawn<DeathrayCue>(core, eye.Center, Vector2.Zero, eye.whoAmI);
    }
}

// Vanilla retargets at frame 180. Show the opening side and full +/-60 degree
// sweep, following the nearest player until then. Never spawn a second beam.
public sealed class DeathrayCue : HardmodeShot
{
    protected override int SourceType => NPCID.MoonLordCore;
    protected override int Warning => 36;
    protected override int Duration => 0;
    protected override int MasterDamage => 0;
    protected override Color Tint => Color.Cyan;
    protected override bool UsesPart => true;
    protected override bool Linked(NPC part) => part.ai[3] == Source.whoAmI &&
        (part.type == NPCID.MoonLordHead && part.ai[0] == 1 ||
         part.type == NPCID.MoonLordFreeEye && part.ai[0] == 4);
    protected override Vector2 PositionAt(int tick) => Part.Center;
    protected override void Draw()
    {
        Vector2 start = Part.Center;
        int target = Player.FindClosest(start, 1, 1);
        if ((uint)target >= Main.maxPlayers)
            return;
        Vector2 dir = Part.DirectionTo(Main.player[target].Center) * 2300;
        float angle = MathHelper.Pi / 3 * (dir.X < 0 ? -1 : 1);
        Line(start, start + dir.RotatedBy(angle), 5, Tint);
        Line(start, start + dir.RotatedBy(-angle), 2, Tint * .8f);
        Ring(start, 25 + Warning - Age, 4, Tint);
        Ring(start + dir.RotatedBy(angle * (1 - 2f * Age / Warning)) * .1f, 9, 4, Color.White);
    }
}
