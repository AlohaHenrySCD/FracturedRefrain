using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.DeepSeek;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.DeepSeek;

public sealed class DeepSeekDrop : SkyAiProjectile
{
    public override SkyAiKind Kind => SkyAiKind.DeepSeek;

    public override void SetStaticDefaults() => Main.projFrames[Type] = 2;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = 135;
        Projectile.penetrate = -1;
        Projectile.hostile = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.damage = 0;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Projectile.frame = Age++ / 5 % 2;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        foreach (Player p in Session.Members)
        {
            if (Projectile.Hitbox.Intersects(p.Hitbox) && CanHitPlayer(p) && ((DeepSeekBoss)Session.Boss).TryHeal(p, 0))
            {
                Projectile.Kill();
                return;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle frame = texture.Frame(1, 2, 0, Projectile.frame);
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 origin = frame.Size() / 2;
        const float scale = 1.65f;
        Color glow = new Color(65, 236, 226);
        for (int i = 7; i > 0; i--)
        {
            float fade = 1f - i / 8f;
            Main.EntitySpriteDraw(texture, pos - Projectile.velocity * (.48f * i), frame,
                glow * (.55f * fade), Projectile.rotation, origin, scale * (.3f + .6f * fade), SpriteEffects.None);
        }
        for (int i = 0; i < 4; i++)
            Main.EntitySpriteDraw(texture, pos + (i * MathHelper.PiOver2).ToRotationVector2() * 2, frame,
                glow * .6f, Projectile.rotation, origin, scale, SpriteEffects.None);
        Main.EntitySpriteDraw(texture, pos, frame, Color.White, Projectile.rotation, origin, scale, SpriteEffects.None);
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, pos, new Rectangle(0, 0, 1, 1),
            new Color(234, 255, 250), MathHelper.PiOver4, new Vector2(.5f), 6f, SpriteEffects.None);
        return false;
    }
}
