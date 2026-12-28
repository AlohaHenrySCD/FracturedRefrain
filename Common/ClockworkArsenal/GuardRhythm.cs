using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class GuardRhythm : ModPlayer
{
    private int marked = -1;
    private ulong expires;
    private ulong lastHeavy;
    private bool struck;

    public override void UpdateDead()
    {
        marked = -1;
        struck = false;
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (ProjectileID.Sets.IsAWhip[proj.type] && Player.ownedProjectileCounts[ModContent.ProjectileType<GuardBellMinion>()] > 0)
        {
            marked = target.whoAmI;
            expires = Main.GameUpdateCount + 60;
        }
    }

    internal bool Consume(int index)
    {
        ulong now = Main.GameUpdateCount;
        if (index != marked || now > expires || struck && now != lastHeavy && now - lastHeavy < 60)
            return false;
        struck = true;
        lastHeavy = now;
        expires = now;
        return true;
    }
}
