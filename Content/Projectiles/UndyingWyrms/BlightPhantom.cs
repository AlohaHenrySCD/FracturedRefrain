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
            WyrmArt.Part(Main.spriteBatch, "BlightWyrmWing", body + new Vector2(flip ? 34 : -34, -52),
                shade * .8f, angle, 133, flip);
            WyrmArt.Part(Main.spriteBatch, "BlightWyrmRibcage", body, shade, angle, 82, flip);
            WyrmArt.Part(Main.spriteBatch, "BlightWyrm", Projectile.Center, shade, angle, 70, flip);
        }
        return false;
    }
}
