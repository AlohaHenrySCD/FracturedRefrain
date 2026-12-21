using FracturedRefrain.Common.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightPhantom : WyrmHazard
{
    protected override int Duration => 72;
    protected override bool Stationary => true;
    protected override bool Dangerous => false;
    private Vector2 Aim => new Vector2(Projectile.ai[0], Projectile.ai[1]) - Projectile.Center;

    public override void AI()
    {
        if (Age != 36 || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        for (int i = -1; i <= 1; i++)
            Projectile.NewProjectile(Projectile.GetSource_FromAI(), Projectile.Center,
                Aim.SafeNormalize(Vector2.UnitY).RotatedBy(i * .32f) * 13, ModContent.ProjectileType<BlightBoneSpear>(), 25, 0);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            if (Age < 36)
                WyrmArt.Dashes(Main.spriteBatch, Projectile.Center, Projectile.Center + Aim, WyrmArt.Soul(1) * .7f, 2);
            bool flip = Aim.X < 0;
            float angle = Aim.ToRotation() + (flip ? MathHelper.Pi : 0);
            Color shade = Color.LightGreen * .58f;
            Vector2 body = Projectile.Center - Aim.SafeNormalize(Vector2.UnitY) * 46;
            WyrmArt.Frame(Main.spriteBatch, "BlightWyrmWing", body, shade * .8f, angle, !flip,
                6, Age / 6 % 5, new Vector2(36, 118));
            WyrmArt.Frame(Main.spriteBatch, "BlightWyrmRibcageBack", body, shade, angle, flip, 2, 1, new Vector2(68, 54));
            WyrmArt.Light("SoulStar", body, shade, angle, .8f);
            WyrmArt.Frame(Main.spriteBatch, "BlightWyrmRibcageFront", body, shade, angle, flip, 2, 1, new Vector2(68, 54));
            WyrmArt.Frame(Main.spriteBatch, "BlightWyrm", Projectile.Center, shade, angle, flip,
                4, Age < 36 ? 1 : 2, new Vector2(28, 56));
        }
        return false;
    }
}
