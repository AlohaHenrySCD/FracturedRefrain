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
        Projectile.width = Projectile.height = 16;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 195;
    }

    public override void AI()
    {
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
                8 - i, new Color(255, 101, 170) * ((6 - i) / 6f));
        ChatGPTLink.Line(Main.spriteBatch, center - step * 2, center, 3, ChatGPTLink.Mint);
        Main.spriteBatch.Draw(needle, center, null, Color.White, Projectile.rotation,
            needle.Size() / 2, Projectile.scale * 1.75f, SpriteEffects.None, 0);
        ChatGPTLink.Line(Main.spriteBatch, center - step * .5f, center + step * .7f, 3, Color.White);
        return false;
    }
}
