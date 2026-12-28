using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class EyeRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.EyeofCthulhu;
    protected override int BaseLife => BossRules.EyeLife;

    protected override void Tick(NPC npc, Player target)
    {
        if (BossRules.FinishedRush(Step, npc.ai[0], npc.ai[1]))
        {
            Vector2 aim = npc.DirectionTo(target.Center) * 7;
            int spread = npc.life * 4 < npc.lifeMax ? 2 : 1;
            for (int i = -spread; i <= spread; i++)
                Fire<BloodFang>(npc, npc.Center, aim.RotatedBy(.21f * i));
        }
        Step = (byte)npc.ai[1];
    }
}

public sealed class BloodFang : BossShot
{
    protected override int SourceType => NPCID.EyeofCthulhu;
    protected override int MasterDamage => BossRules.Fang;
    protected override Color Tint => Color.Red;
    protected override Vector2 FlightAt(float tick) =>
        Origin + Aim * tick + Vector2.UnitY * (.012f * tick * tick);
}
