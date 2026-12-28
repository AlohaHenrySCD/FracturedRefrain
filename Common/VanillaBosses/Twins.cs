using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class RetinazerRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.Retinazer;
    protected override int BaseLife => BossRules.RetinazerLife;
    protected override int? BaseDefense => 12;
    protected override void Tick(NPC npc, Player target)
    {
        // The rapid broadside lasts 180 ticks. One fan per broadside.
        if (npc.ai[0] != 3 || npc.ai[1] != 1)
            Step = 0;
        else if (Step == 0 && npc.ai[2] >= 60 && HardmodeShot.Fighting(npc))
        {
            Step = 1;
            Vector2 ray = npc.DirectionTo(target.Center + target.velocity * 12) * 2000;
            for (int i = -1; i <= 1; i++)
                Fire<TwinSniper>(npc, npc.Center, ray.RotatedBy(.17f * i));
        }
    }
}

public sealed class SpazmatismRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.Spazmatism;
    protected override int BaseLife => BossRules.SpazmatismLife;
    protected override int? BaseDefense => 12;
    protected override void Tick(NPC npc, Player target)
    {
        // Stop one tick before vanilla changes target to 255 and starts its charge chain.
        if (npc.ai[0] != 3 || npc.ai[1] != 0 || npc.ai[2] < 399)
            Step = 0;
        else if (Step == 0 && !NPC.IsMechQueenUp && HardmodeShot.Fighting(npc))
        {
            Step = 1;
            Vector2 dash = npc.DirectionTo(target.Center) * 19;
            Fire<FlameRush>(npc, npc.Center, dash);
            for (int i = 1; i <= 3; i++)
                Fire<CursedPillar>(npc, npc.Center + dash * (6 * i), -Vector2.UnitY * 175, i);
        }
    }
}

public sealed class TwinSniper : WarningBeam
{
    protected override int SourceType => NPCID.Retinazer;
    protected override int MasterDamage => BossRules.Sniper;
    protected override Color Tint => Color.Red;
    protected override int Warning => 33;
}

public sealed class FlameRush : RushPath
{
    protected override int SourceType => NPCID.Spazmatism;
    protected override Color Tint => Color.LimeGreen;
}

public sealed class CursedPillar : WarningBeam
{
    protected override int SourceType => NPCID.Spazmatism;
    protected override int MasterDamage => BossRules.Flame;
    protected override Color Tint => Color.LimeGreen;
    protected override int Warning => 30 + 6 * (int)Projectile.ai[2];
    protected override int Duration => 22;
    protected override float Width => 24;
    protected override float Sweep => .65f;
}
