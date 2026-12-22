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

    internal const int Down = 0, Up = 1, Horizontal = 2, Vertical = 3, Track = 4;
    internal const int TrackTicks = 220;
    private const int Width = 18, ActiveTicks = 12, Warning = 36;
    private Vector2 HalfSpan
    {
        get
        {
            Rectangle arena = SkyAiLayout.Arena(Session.Center);
            float x = arena.Width * 8f, y = arena.Height * 8f;
            return Variant switch
            {
                Down => new Vector2(x, y),
                Up => new Vector2(x, -y),
                Vertical => new Vector2(0, y),
                _ => new Vector2(x, 0)
            };
        }
    }
    private bool Tight => Variant != Track && Age > Warning && Age <= Warning + ActiveTicks;
    private bool hitLocalPlayer;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = TrackTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        // Damage() follows AI(), so Age counts the current update as well.
        Age++;
        if (Variant == Track)
        {
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, TrackTicks - Age + 1);
            return;
        }
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, Warning + ActiveTicks - Age + 1);
        Projectile.frame = Tight ? 1 : 0;
        if (Main.netMode != NetmodeID.Server && Age == Warning + 1 && Variant is Down or Horizontal)
            SoundEngine.PlaySound(SoundID.Item39 with { Pitch = .35f, Volume = .65f }, Projectile.Center);
    }

    public override bool? CanDamage() => Tight ? null : false;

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
        if (Main.netMode == NetmodeID.Server || Session == null)
            return false;
        SpriteBatch batch = Main.spriteBatch;
        Vector2 a = Origin - HalfSpan - Main.screenPosition;
        Vector2 b = Origin + HalfSpan - Main.screenPosition;
        Color pink = ChatGPTLink.Pink;
        if (Variant == Track)
        {
            float fade = Math.Clamp((TrackTicks - Age) / 12f, 0, 1);
            float charge = Math.Min(1, Age / 42f);
            ChatGPTLink.Line(batch, a, b, 9, pink * (.25f * fade));
            ChatGPTLink.Line(batch, a, b, 3, pink * (.9f * fade));
            Vector2 pull = HalfSpan * charge;
            ChatGPTLink.Line(batch, a, a + pull, 1, Color.White * fade);
            ChatGPTLink.Line(batch, b, b - pull, 1, Color.White * fade);
        }
        else if (!Tight)
        {
            float progress = Age / (float)Warning;
            Vector2 edge = new Vector2(-HalfSpan.Y, HalfSpan.X).SafeNormalize(Vector2.UnitY) * (Width / 2f - 1);
            ChatGPTLink.Line(batch, a, b, Width, pink * (.12f + .22f * progress));
            ChatGPTLink.Line(batch, a + edge, b + edge, 3, pink);
            ChatGPTLink.Line(batch, a - edge, b - edge, 3, pink);
            Vector2 pull = HalfSpan * progress;
            ChatGPTLink.Line(batch, a, a + pull, 4, ChatGPTLink.Mint);
            ChatGPTLink.Line(batch, b, b - pull, 4, ChatGPTLink.Mint);
        }
        else
        {
            ChatGPTLink.Line(batch, a, b, Width, new Color(232, 75, 123));
            ChatGPTLink.Line(batch, a, b, Width - 4, pink);
            ChatGPTLink.Line(batch, a, b, 8, Color.White);
        }

        Texture2D knot = TextureAssets.Projectile[Type].Value;
        Rectangle frame = knot.Frame(1, 2, 0, Projectile.frame);
        float angle = HalfSpan.ToRotation();
        batch.Draw(knot, a, frame, Color.White, angle, frame.Size() / 2, 1.6f, SpriteEffects.None, 0);
        batch.Draw(knot, b, frame, Color.White, angle + MathHelper.Pi, frame.Size() / 2, 1.6f, SpriteEffects.None, 0);
        return false;
    }
}
