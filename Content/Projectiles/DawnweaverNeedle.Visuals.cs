using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverNeedle
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        float opacity = Projectile.owner == Main.myPlayer ? 1f : .48f;
        Vector2 tip = Projectile.Center;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.identity != Projectile.ai[0] ||
                p.ModProjectile is not DawnweaverHoldout holdout)
                continue;
            // The soft beam's bright core spans about 19 of 64 rows, or 2 px at this width.
            DawnweaverHoldout.Silk(holdout.ThreadAnchor, tip, new Color(255, 154, 105, 0) * (.74f * opacity), 6.5f);
            break;
        }
        if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streak))
        {
            // The cache contains substeps. Stretch one tapered highlight over the travelled path.
            for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;
                float length = Vector2.Distance(tip, Projectile.oldPos[i] + Projectile.Size / 2);
                Main.EntitySpriteDraw(streak, tip - Main.screenPosition, null,
                    new Color(255, 125, 119, 0) * opacity, Projectile.rotation,
                    new Vector2(streak.Width * .9f, streak.Height * .5f),
                    new Vector2(length / streak.Width, .35f), SpriteEffects.None);
                break;
            }
        }
        DrawNeedle(TextureAssets.Projectile[Type].Value, tip, Projectile.rotation, .55f, opacity);
        return false;
    }

    internal static void DrawNeedle(Texture2D needle, Vector2 tip, float angle, float scale, float opacity)
    {
        // The shaft runs from the eye (8,69) to the top right corner of the 90x80 sprite.
        Main.EntitySpriteDraw(needle, tip - Main.screenPosition, null, Color.White * opacity,
            angle + .70f, new Vector2(needle.Width, 0), scale, SpriteEffects.None);
    }
}
