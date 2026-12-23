using Terraria;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedStarlightStream : PlayerStarryStream
{
    protected override float HomingRange => 720f;
    protected override float TurnRate => Projectile.localAI[0] < 8f ? 0.095f : 0.19f;

    protected override NPC FindHomingTarget()
    {
        if (Projectile.owner != Main.myPlayer)
        {
            int slot = (int)Projectile.ai[2] - 1;
            return (uint)slot < Main.maxNPCs && Main.npc[slot].active ? Main.npc[slot] : null;
        }

        NPC target = base.FindHomingTarget();
        int next = target == null ? 0 : target.whoAmI + 1;
        if (Projectile.ai[2] != next)
        {
            Projectile.ai[2] = next;
            Projectile.netUpdate = true;
        }
        return target;
    }
}
