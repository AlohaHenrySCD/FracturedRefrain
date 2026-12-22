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
        Projectile.width = Projectile.height = 18;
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
        Projectile.frame = Variant % 2;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode != NetmodeID.Server)
        {
            if (Age == 0 && Variant == 0)
                SoundEngine.PlaySound(SoundID.Item12 with { Pitch = 0.38f, Volume = 0.65f }, Projectile.Center);
            if ((Age + Variant) % 4 == 0)
                Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted, -Projectile.velocity * 0.08f,
                    80, Projectile.frame == 0 ? new Color(185, 163, 255) : new Color(255, 157, 218), 0.8f).noGravity = true;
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
        Vector2 origin = frame.Size() / 2;
        const float scale = 1.65f;
        Color glow = Projectile.frame == 0 ? new Color(180, 122, 255) : new Color(255, 118, 212);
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
            Color.White, MathHelper.PiOver4, new Vector2(.5f), 6f, SpriteEffects.None);
        return false;
    }
}
