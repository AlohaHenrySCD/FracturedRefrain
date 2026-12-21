using System;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.ChatGPT;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.ChatGPT;

public sealed class ChatGPTThread : SkyAiProjectile
{
    public override SkyAiKind Kind => SkyAiKind.ChatGPT;
    public override bool IgnorePlayerDefense => true;

    private const int Width = 18, ActiveTicks = 12;
    private int Warning => Variant == 2 ? 30 : 36;
    private Vector2 HalfSpan => new(58 * 16, (Variant == 1 ? -28 : 28) * 16);
    private bool Tight => Age > Warning && Age <= Warning + ActiveTicks;
    private bool hitLocalPlayer;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 36 + ActiveTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        // Damage() follows AI(), so Age counts the current update as well.
        Age++;
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, Warning + ActiveTicks - Age + 1);
        Projectile.frame = Tight ? 1 : 0;
        if (Main.netMode != NetmodeID.Server && Age == Warning + 1)
            SoundEngine.PlaySound(SoundID.Item39 with { Pitch = .35f, Volume = .65f }, Projectile.Center);
    }

    // Hostile projectile hurt is evaluated independently on each victim's machine.
    protected override bool AllowsHit(Player player) => Tight && !hitLocalPlayer;

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (target.whoAmI == Main.myPlayer)
            hitLocalPlayer = true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        return Tight && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Origin - HalfSpan, Origin + HalfSpan, Width, ref distance);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        SpriteBatch batch = Main.spriteBatch;
        Vector2 a = Origin - HalfSpan - Main.screenPosition;
        Vector2 b = Origin + HalfSpan - Main.screenPosition;
        Color pink = ChatGPTLink.Pink;
        if (!Tight)
        {
            float progress = Age / (float)Warning;
            Vector2 edge = new Vector2(-HalfSpan.Y, HalfSpan.X).SafeNormalize(Vector2.UnitY) * (Width / 2f - 1);
            ChatGPTLink.Line(batch, a, b, Width, pink * (.12f + .22f * progress));
            ChatGPTLink.Line(batch, a + edge, b + edge, 2, pink);
            ChatGPTLink.Line(batch, a - edge, b - edge, 2, pink);
            Vector2 pull = HalfSpan * progress;
            ChatGPTLink.Line(batch, a, a + pull, 2, ChatGPTLink.Mint);
            ChatGPTLink.Line(batch, b, b - pull, 2, ChatGPTLink.Mint);
        }
        else
        {
            ChatGPTLink.Line(batch, a, b, Width, new Color(232, 75, 123));
            ChatGPTLink.Line(batch, a, b, Width - 4, pink);
            ChatGPTLink.Line(batch, a, b, 6, ChatGPTLink.Mint);
        }

        Texture2D knot = TextureAssets.Projectile[Type].Value;
        Rectangle frame = knot.Frame(1, 2, 0, Projectile.frame);
        float angle = HalfSpan.ToRotation();
        batch.Draw(knot, a, frame, Color.White, angle, frame.Size() / 2, 1, SpriteEffects.None, 0);
        batch.Draw(knot, b, frame, Color.White, angle + MathHelper.Pi, frame.Size() / 2, 1, SpriteEffects.None, 0);
        return false;
    }
}
