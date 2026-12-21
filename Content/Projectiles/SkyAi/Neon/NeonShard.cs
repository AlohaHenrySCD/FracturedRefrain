using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.Neon;

public sealed class NeonShard : SkyAiProjectile
{
    public override SkyAiKind Kind => SkyAiKind.Neon;
    internal const int Lifetime = 110;

    public override void SetStaticDefaults() => Main.projFrames[Type] = 2;

    public override void SetDefaults()
    {
        Projectile.aiStyle = -1;
        Projectile.width = Projectile.height = 12;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Lifetime;
    }

    public override void AI()
    {
        if (Age >= Lifetime)
        {
            Projectile.Kill();
            return;
        }
        Projectile.frame = Age / 5 % 2;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode != NetmodeID.Server)
        {
            if (Age == 0 && Variant == 0)
                SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.38f, Volume = 0.65f }, Projectile.Center);
            if ((Age + Variant) % 4 == 0)
                Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted, -Projectile.velocity * 0.08f,
                    60, Projectile.frame == 0 ? Color.Cyan : Color.HotPink, 0.9f).noGravity = true;
        }
        Age++;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle frame = texture.Frame(1, 2, 0, Projectile.frame);
        Vector2 pos = Projectile.Center - Main.screenPosition;
        for (int i = 2; i >= 0; i--)
            Main.spriteBatch.Draw(texture, pos - Projectile.velocity * (i * 0.60f), frame,
                Color.White * (i == 0 ? 1f : 0.42f / i), Projectile.rotation, frame.Size() / 2,
                Projectile.scale, SpriteEffects.None, 0);
        return false;
    }
}
