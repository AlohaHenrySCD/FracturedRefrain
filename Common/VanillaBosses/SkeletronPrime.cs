using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class PrimeRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.SkeletronPrime;
    protected override int BaseLife => BossRules.PrimeLife;
    protected override int? BaseDefense => 28;
    protected override void Tick(NPC npc, Player target)
    {
        if (npc.ai[1] != 1 || npc.ai[2] != 90 || !HardmodeShot.Fighting(npc))
            return;
        Vector2 focus = target.Center + target.velocity * 10;
        foreach (NPC part in Main.ActiveNPCs)
        {
            if (part.ai[1] != npc.whoAmI)
                continue;
            if (part.type is NPCID.PrimeCannon or NPCID.PrimeLaser)
                Fire<PrimeLaser>(npc, part.Center, part.DirectionTo(focus) * 1650, part.whoAmI);
            if (part.type is NPCID.PrimeSaw or NPCID.PrimeVice)
                Fire<PrimeBlade>(npc, part.Center, part.DirectionTo(focus) * 12, part.whoAmI);
        }
    }
}

public sealed class PrimeLaser : WarningBeam
{
    protected override int SourceType => NPCID.SkeletronPrime;
    protected override int MasterDamage => BossRules.Laser;
    protected override Color Tint => Color.Red;
    protected override bool UsesPart => true;
    protected override bool Linked(NPC part) =>
        part.type is NPCID.PrimeCannon or NPCID.PrimeLaser && part.ai[1] == Source.whoAmI;
}

public sealed class PrimeBlade : HardmodeShot
{
    protected override int SourceType => NPCID.SkeletronPrime;
    protected override int MasterDamage => BossRules.Saw;
    protected override int Size => 26;
    protected override int Preview => 54;
    protected override Color Tint => Color.OrangeRed;
    protected override bool UsesPart => true;
    protected override bool Linked(NPC part) =>
        part.type is NPCID.PrimeSaw or NPCID.PrimeVice && part.ai[1] == Source.whoAmI;
    protected override void Draw()
    {
        base.Draw();
        if (Live)
            Ring(Projectile.Center, 12, 4, Tint);
    }
}
