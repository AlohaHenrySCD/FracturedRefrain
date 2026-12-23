using FracturedRefrain.Common.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.ShamanGrove;

internal sealed class WraithBolt : ArmAttack
{
    internal const int RawDamage = 23;
    internal static readonly Vector2 FrameOrigin = new(14);
    private int Element => (int)Projectile.ai[0];
    protected override int WardRadius => 20;
    public override void SetStaticDefaults() => Main.projFrames[Type] = 4;
    public override void SetDefaults() => Configure(14, 135);

    protected override void Trail()
    {
        Projectile.rotation += .12f;
        Projectile.frame = ++Projectile.frameCounter / 5 % 4;
        WraithElement.Trail(Projectile.Center, Projectile.velocity, Element, 2);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server)
            Main.spriteBatch.Draw(TextureAssets.Projectile[Type].Value, Projectile.Center - Main.screenPosition,
                new Rectangle(0, Projectile.frame * 28, 28, 28), lightColor.MultiplyRGB(WraithElement.Tint(Element)),
                Projectile.rotation, FrameOrigin, Projectile.scale, SpriteEffects.None, 0);
        return false;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info) => WraithElement.Inflict(target, Element);
}
