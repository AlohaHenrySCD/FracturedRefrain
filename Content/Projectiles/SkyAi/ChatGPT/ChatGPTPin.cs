using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.ChatGPT;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.ChatGPT;

public sealed class ChatGPTPin : SkyAiProjectile
{
    public override SkyAiKind Kind => SkyAiKind.ChatGPT;
    public override bool IgnorePlayerDefense => true;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 130;
    }

    public override void AI()
    {
        if (Session.Locked)
        {
            Projectile.Kill();
            return;
        }
        Age++;
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 center = Projectile.Center - Main.screenPosition;
        Texture2D needle = TextureAssets.Projectile[Type].Value;
        Vector2 step = Projectile.velocity;
        for (int i = 1; i <= 5 && i <= Age; i++)
            ChatGPTLink.Line(Main.spriteBatch, center - step * (i - 1), center - step * i,
                2, ChatGPTLink.Pink * ((6 - i) / 6f));
        Main.spriteBatch.Draw(needle, center, null, Color.White, Projectile.rotation,
            needle.Size() / 2, Projectile.scale, SpriteEffects.None, 0);
        return false;
    }
}
