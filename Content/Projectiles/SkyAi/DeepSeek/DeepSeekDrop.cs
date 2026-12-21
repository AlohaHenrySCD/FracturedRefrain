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
        Projectile.width = Projectile.height = 14;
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
        for (int i = 3; i >= 0; i--)
            Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition - Projectile.velocity * (0.5f * i),
                frame, i == 0 ? Color.White : new Color(60, 180, 255, 0) * (0.48f - i * 0.1f),
                0, new Vector2(10), 1 - 0.17f * i, SpriteEffects.None);
        return false;
    }
}
