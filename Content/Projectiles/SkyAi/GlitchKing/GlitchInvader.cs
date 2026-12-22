using System;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.SkyAi.GlitchKing;

public sealed class GlitchInvader : GlitchKingProjectile
{
    protected override int Frames => 2;
    protected override int RawDamage => 20;
    protected override int Lifetime => 280;
    protected override Point Hitbox => new(44, 30);
    protected override float Scale => 1.5f;
    private int Beat => Fast ? 14 : 19;

    protected override void Step()
    {
        int step = Age / Beat;
        Projectile.frame = step % 2;
        int shift = 3 - Math.Abs((step + 3) % 12 - 6);
        Projectile.Center = Origin + new Vector2(shift * 85, (step + 3) / 6 * 88);
        if (Age % Beat == Beat - 1 && (step + Variant) % 3 == 0)
            Spawn<GlitchBeam>(Boss, Projectile.Center + Vector2.UnitY * 24, Vector2.UnitY * (Fast ? 19 : 15));
    }

    protected override void DrawBehind()
    {
        if ((Age / Beat + Variant) % 3 != 0)
            return;
        Line(Projectile.Center, Projectile.Center + Vector2.UnitY * 130, 3, Color.HotPink * 0.66f);
        int beam = ModContent.ProjectileType<GlitchBeam>();
        Main.instance.LoadProjectile(beam);
        Texture2D texture = TextureAssets.Projectile[beam].Value;
        Main.spriteBatch.Draw(texture, Projectile.Center + Vector2.UnitY * 42 - Main.screenPosition,
            texture.Frame(1, 2), Color.White, 0, new Vector2(16), 1.25f, SpriteEffects.None, 0);
    }
}
