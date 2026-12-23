using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class FrostMist : ArmAttack
{
    public override void SetStaticDefaults() => Main.projFrames[Type] = 4;
    public override void SetDefaults()
    {
        Configure(112, 80, false);
        Projectile.height = 52;
        Projectile.penetrate = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        WraithElement.Inflict(target, 0);
        target.AddBuff(BuffID.Slow, 60);
    }

    protected override void Trail() =>
        WraithElement.Trail(Projectile.Center + new Vector2(Main.rand.Next(-48, 49), Main.rand.Next(-16, 17)),
            -Vector2.UnitY, 0, 2);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color tint = lightColor.MultiplyRGB(WraithElement.Tint(0)) * .55f;
        for (int i = -2; i <= 2; i++)
        {
            float wave = System.MathF.Sin(Projectile.timeLeft * .1f + i);
            Vector2 offset = new(i * 18, wave * 7);
            Main.spriteBatch.Draw(TextureAssets.Projectile[Type].Value, Projectile.Center + offset - Main.screenPosition,
                new Rectangle(0, (Projectile.timeLeft / 5 + i + 2) % 4 * 28, 28, 28), tint, 0,
                WraithBolt.FrameOrigin, 1.4f, SpriteEffects.None, 0);
        }
        return false;
    }
}
