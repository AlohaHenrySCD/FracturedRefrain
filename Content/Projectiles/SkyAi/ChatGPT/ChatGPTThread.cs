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

    internal const int Down = 0, Up = 1, Horizontal = 2, Vertical = 3, Track = 4, VerticalTrack = 5;
    internal const int WheelThree = 6, WheelFour = 9;
    internal const int TrackTicks = 220, WheelTicks = 204;
    private const int Width = 18, ActiveTicks = 12, Warning = 28;
    internal static bool IsTrack(int variant) => variant is Track or VerticalTrack;
    private bool Wheel => Variant >= WheelThree;
    private int Lifetime => IsTrack(Variant) ? TrackTicks : Wheel ? WheelTicks : Warning + ActiveTicks;
    private bool Tight => !IsTrack(Variant) && Age > Warning && Age <= Lifetime;
    private bool hitLocalPlayer;

    // Clip both halves separately for player-centered cuts. Draw and collision share endpoints.
    private (Vector2 Start, Vector2 End) Segment()
    {
        Rectangle arena = SkyAiLayout.Arena(Session.Center);
        Vector2 size = new(arena.Width * 16, arena.Height * 16);
        Vector2 axis;
        if (Wheel)
        {
            int first = Variant >= WheelFour ? WheelFour : WheelThree;
            int count = first == WheelFour ? 4 : 3;
            float angle = MathHelper.Pi * (Variant - first) / count + Math.Max(0, Age - Warning) * .012f;
            axis = angle.ToRotationVector2();
        }
        else
            axis = Variant switch
            {
                Down => size,
                Up => new Vector2(size.X, -size.Y),
                Vertical or VerticalTrack => Vector2.UnitY,
                _ => Vector2.UnitX
            };

        Vector2 low = new(arena.Left * 16, arena.Top * 16);
        Vector2 high = low + size;
        Vector2 Edge(Vector2 direction)
        {
            float x = direction.X == 0 ? float.PositiveInfinity :
                ((direction.X > 0 ? high.X : low.X) - Origin.X) / direction.X;
            float y = direction.Y == 0 ? float.PositiveInfinity :
                ((direction.Y > 0 ? high.Y : low.Y) - Origin.Y) / direction.Y;
            return Origin + direction * Math.Min(x, y);
        }
        return (Edge(-axis), Edge(axis));
    }

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3400;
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
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, Lifetime - Age + 1);
        Projectile.frame = Tight ? 1 : 0;
        if (Main.netMode != NetmodeID.Server && Age == Warning + 1 && Variant is Down or WheelThree or WheelFour)
            SoundEngine.PlaySound(SoundID.Item39 with { Pitch = .35f, Volume = .65f }, Projectile.Center);
    }

    public override bool? CanDamage() => Tight ? null : false;

    // Hostile projectile hurt is evaluated independently on each victim's machine.
    protected override bool AllowsHit(Player player) => Tight && (Wheel || !hitLocalPlayer);

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (target.whoAmI == Main.myPlayer)
            hitLocalPlayer = true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Tight || Session == null)
            return false;
        var (start, end) = Segment();
        float distance = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            start, end, Width, ref distance);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Session == null)
            return false;
        SpriteBatch batch = Main.spriteBatch;
        var (start, end) = Segment();
        Vector2 a = start - Main.screenPosition;
        Vector2 b = end - Main.screenPosition;
        Vector2 halfSpan = (b - a) * .5f;
        Color pink = ChatGPTLink.Pink;
        if (IsTrack(Variant))
        {
            float fade = Math.Clamp((TrackTicks - Age) / 12f, 0, 1);
            float charge = Math.Min(1, Age / 36f);
            ChatGPTLink.Line(batch, a, b, 9, pink * (.25f * fade));
            ChatGPTLink.Line(batch, a, b, 3, pink * (.9f * fade));
            Vector2 pull = halfSpan * charge;
            ChatGPTLink.Line(batch, a, a + pull, 1, Color.White * fade);
            ChatGPTLink.Line(batch, b, b - pull, 1, Color.White * fade);
        }
        else if (!Tight)
        {
            float progress = Age / (float)Warning;
            Vector2 edge = new Vector2(-halfSpan.Y, halfSpan.X).SafeNormalize(Vector2.UnitY) * (Width / 2f - 1);
            ChatGPTLink.Line(batch, a, b, Width, pink * (.12f + .22f * progress));
            ChatGPTLink.Line(batch, a + edge, b + edge, 3, pink);
            ChatGPTLink.Line(batch, a - edge, b - edge, 3, pink);
            Vector2 pull = halfSpan * progress;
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
        float angle = halfSpan.ToRotation();
        batch.Draw(knot, a, frame, Color.White, angle, frame.Size() / 2, 1.6f, SpriteEffects.None, 0);
        batch.Draw(knot, b, frame, Color.White, angle + MathHelper.Pi, frame.Size() / 2, 1.6f, SpriteEffects.None, 0);
        return false;
    }
}
