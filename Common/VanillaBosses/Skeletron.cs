using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class SkeletronRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.SkeletronHead;
    protected override int BaseLife => BossRules.SkullLife;

    protected override void Tick(NPC npc, Player target)
    {
        if (npc.ai[1] != 1)
        {
            Timer = 0;
            return;
        }
        foreach (NPC part in Main.ActiveNPCs)
            if (part.type == NPCID.SkeletronHand && part.ai[1] == npc.whoAmI)
                return;

        if (Timer++ % 105 != 0)
            return;
        Step ^= 1;
        for (int i = 0; i < 4; i++)
            Fire<SpiralBone>(npc, npc.Center, (i * MathHelper.PiOver2 + Step * MathHelper.PiOver4).ToRotationVector2());
    }
}

public sealed class SpiralBone : BossShot
{
    protected override int SourceType => NPCID.SkeletronHead;
    protected override int MasterDamage => BossRules.Bone;
    protected override Color Tint => Color.Wheat;
    protected override int Duration => 135;
    protected override Vector2 FlightAt(float tick) => Origin + Aim.RotatedBy(tick * .012f) * (tick * 4);
}
