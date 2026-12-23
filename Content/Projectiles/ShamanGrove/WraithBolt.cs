using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class WraithBolt : ModProjectile
{
    internal const int RawDamage = 20; // Hostile projectile x2, Master x3.
    private int Element => (int)Projectile.ai[0];
    private bool InSwamp => Grove.Active && Projectile.ai[1] is -1 or 1 &&
        Grove.Swamp(Projectile.Center.ToTileCoordinates()) == Projectile.ai[1];
    public override string LocalizationCategory => "ShamanGrove";
    public override void SetStaticDefaults() => Main.projFrames[Type] = 4;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.hostile = true;
        Projectile.timeLeft = 135;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        int side = (int)Projectile.ai[1];
        float gap = (Projectile.Center.X - Grove.VillageEdge(side)) * side - Projectile.width / 2f;
        if (!InSwamp || gap < 0 || gap + Projectile.velocity.X * side < 0)
        {
            Projectile.Kill();
            return;
        }
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.rotation += .12f;
        Projectile.frame = ++Projectile.frameCounter / 5 % 4;
        WraithElement.Trail(Projectile.Center, Projectile.velocity, Element, 2);
    }

    public override bool CanHitPlayer(Player target) => InSwamp && Grove.Swamp(target) == Projectile.ai[1];
    public override void OnHitPlayer(Player target, Player.HurtInfo info) => WraithElement.Inflict(target, Element);
    public override Color? GetAlpha(Color lightColor) => WraithElement.Tint(Element);
}
