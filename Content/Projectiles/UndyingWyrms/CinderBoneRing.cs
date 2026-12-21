using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class CinderBoneRing : WyrmHazard
{
    protected override int Duration => 54;
    protected override int Size => 34;

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server)
        {
            Projectile.rotation += .18f;
            Trail(0);
        }
        if (Age == 53 && Main.netMode != NetmodeID.MultiplayerClient)
            for (int i = 0; i < 4; i++)
                Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center,
                    Vector2.UnitX.RotatedBy(i * MathHelper.PiOver2) * 12, ModContent.ProjectileType<CinderFlameSpike>(), 26, 0);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        lightColor = Color.White;
        if (Main.netMode != NetmodeID.Server && Age > 28)
            for (int i = 0; i < 4; i++)
                WyrmArt.Dashes(Main.spriteBatch, Projectile.Center,
                    Projectile.Center + Vector2.UnitX.RotatedBy(i * MathHelper.PiOver2) * 125, WyrmArt.Soul(0), 2);
        return true;
    }

    public override void OnKill(int timeLeft) => WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(0));
}
