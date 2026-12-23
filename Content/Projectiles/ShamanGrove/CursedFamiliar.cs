using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class CursedFamiliar : ArmAttack
{
    protected override int WardRadius => 16;
    internal const int RawDamage = 18;
    private const int Lifetime = 150;
    public override void SetDefaults() => Configure(22, Lifetime, false);

    internal static bool CanSummon(int parent)
    {
        int count = 0;
        foreach (Projectile other in Main.ActiveProjectiles)
            if (other.type == ModContent.ProjectileType<CursedFamiliar>() &&
                (other.ai[0] == parent || ++count >= 8))
                return false;
        return true;
    }

    protected override bool Advance()
    {
        var arm = Summoner;
        if (arm == null || !arm.NPC.HasValidTarget)
            return false;
        Player target = Main.player[arm.NPC.target];
        if (target.dead || target.ghost || Grove.Swamp(target) != Side)
            return false;

        int age = Lifetime - Projectile.timeLeft;
        if (age < 44)
        {
            Vector2 orbit = new Vector2(48, 0).RotatedBy(age * .14f * Side);
            Projectile.velocity = (arm.NPC.Center + orbit - new Vector2(0, 36) - Projectile.Center) * .28f;
        }
        else
        {
            Vector2 pursuit = (target.Center - Projectile.Center).SafeNormalize(Vector2.Zero) * 6.6f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, pursuit, .095f);
        }
        Projectile.spriteDirection = Projectile.velocity.X >= 0 ? 1 : -1;
        Projectile.rotation = Projectile.velocity.X * .035f;
        return true;
    }
}
