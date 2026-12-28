using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class KingSlimeRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.KingSlime;
    protected override int BaseLife => BossRules.SlimeLife;
    protected override int? BaseDefense => 12;

    protected override void Tick(NPC npc, Player target)
    {
        // Vanilla's fourth jump resets the jump index and launches at -13.
        if (npc.ai[1] == 0 && npc.velocity.Y <= -12f)
            Step = 1;
        if (Step == 1 && npc.velocity.Y > 0)
            Step = 2;
        if (Step == 2 && npc.velocity.Y == 0)
        {
            Step = 0;
            Vector2 from = npc.Bottom - Vector2.UnitY * 10;
            for (int i = -1; i <= 1; i++)
                Fire<GelWave>(npc, from, new Vector2(6 * i, i == 0 ? -7 : 0));
        }

        // The destination is server-local. Vanilla teleports at tick 60 of state 5.
        if (npc.ai[1] == 5 && npc.ai[0] == 30 && BossRules.BelowHalf(npc.life, npc.lifeMax))
        {
            Vector2 landing = new(npc.localAI[1], npc.localAI[2]);
            if (WorldGen.InWorld((int)landing.X / 16, (int)landing.Y / 16))
                Fire<SlimeLanding>(npc, landing, Vector2.Zero);
        }
    }
}

public sealed class GelWave : BossShot
{
    protected override int SourceType => NPCID.KingSlime;
    protected override int MasterDamage => BossRules.Gel;
    protected override Color Tint => Color.DeepSkyBlue;
    protected override int Size => 18;
    protected override Vector2 FlightAt(float tick) => Origin + Aim * tick +
        Vector2.UnitY * (Aim.X == 0 ? .075f * tick * tick : -10 * System.MathF.Abs(System.MathF.Sin(tick * .14f)));
}

public sealed class SlimeLanding : BossShot
{
    protected override int SourceType => NPCID.KingSlime;
    protected override int MasterDamage => 0;
    protected override int Duration => 0;
    protected override Color Tint => Color.DeepSkyBlue;
    protected override void Draw()
    {
        Ring(Origin, 54, 5, Tint, .28f);
        Ring(Origin, 54 * (Warning - Age) / (float)Warning, 3, Color.Cyan, .28f);
    }
}
