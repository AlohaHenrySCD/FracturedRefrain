using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class BrainRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.BrainofCthulhu;
    protected override int BaseLife => BossRules.BrainLife;

    protected override void Tick(NPC npc, Player target)
    {
        if (npc.ai[0] >= 0 || ++Timer < 150 || npc.ai[0] != -1 || npc.alpha != 0)
            return;
        Timer = 0;
        Step ^= 1;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 velocity = new(10 * side, Step == 0 ? 7 : -7);
            Fire<BrainPhantom>(npc, target.Center - velocity * 24, velocity);
        }
    }
}

public sealed class BrainPhantom : BossShot
{
    protected override int SourceType => NPCID.BrainofCthulhu;
    protected override int MasterDamage => BossRules.Phantom;
    protected override Color Tint => Color.HotPink;
    protected override int Size => 44;
    protected override int Warning => 36;
    // Keep the lock point halfway between the original start and end.
    protected override int Duration => (int)System.MathF.Round(48 / BossPace.Speed);
    protected override int Preview => Duration;

    protected override void Draw()
    {
        if (!Live)
            base.Draw();
        Vector2 center = Projectile.Center;
        Color color = Tint * (Live ? 1f : .55f);
        for (int side = -1; side <= 1; side += 2)
            Ring(center + new Vector2(10 * side, -3), 12, 8, color, 1.22f);
        Ring(center + Vector2.UnitY * 7, 7, 5, Color.White);
    }
}
