using System;
using System.IO;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.DeepSeek;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.DeepSeek;

public sealed class DeepSeekWave : SkyAiProjectile
{
    // Keep the gap fixed even when the next attack starts in phase two.
    internal const int Wide = 1, Well = 2, Narrow = 3;
    private const int Radius = 96;
    internal const int PipeWidth = 46, PipeWarning = 42;
    internal const float Speed = 12.5f;
    private readonly byte[] hits = new byte[32];
    private int Warning => Variant == Well ? 36 : PipeWarning;
    private static int CrossingTicks => (int)MathF.Ceiling((SkyAiLayout.Arena(Point.Zero).Width * 16 - PipeWidth) / Speed) + 1;
    private int Duration => Variant == Well ? 18 : CrossingTicks;
    private int HalfGap => Variant == Narrow ? 15 * 8 : 20 * 8;
    public override SkyAiKind Kind => SkyAiKind.DeepSeek;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 3;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = PipeWidth;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = PipeWarning + CrossingTicks + 1;
        Projectile.penetrate = -1;
        Projectile.hostile = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.damage = 0;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    protected override void WriteExtraProjectileAI(BinaryWriter writer) => writer.Write(hits);
    protected override void ReadExtraProjectileAI(BinaryReader reader) => reader.BaseStream.ReadExactly(hits);

    public override void AI()
    {
        int t = Age++ - Warning;
        if (t >= Duration || Variant is not (Wide or Narrow or Well))
        {
            Projectile.Kill();
            return;
        }
        if (t < 0)
            return;

        Projectile.Center = Origin + LockedVector * t;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (t == 0)
            Projectile.netUpdate = true;
        foreach (Player p in Session.Members)
        {
            int i = p.whoAmI;
            byte bit = (byte)(1 << (i & 7));
            if ((hits[i >> 3] & bit) != 0 || !CanHitPlayer(p) || !Intersects(p.Hitbox) ||
                !((DeepSeekBoss)Session.Boss).TryHeal(p, Variant == Well ? 2 : 1))
                continue;
            hits[i >> 3] |= bit;
            Projectile.netUpdate = true;
        }
    }

    internal bool CanGraze(int player) => Age > Warning && Age <= Warning + Duration &&
        (hits[player >> 3] & (1 << (player & 7))) == 0;

    internal bool Intersects(Rectangle box)
    {
        Vector2 c = Projectile.Center;
        if (Variant == Well)
        {
            float x = Math.Clamp(c.X, box.Left, box.Right) - c.X;
            float y = Math.Clamp(c.Y, box.Top, box.Bottom) - c.Y;
            return x * x + y * y <= Radius * Radius;
        }
        return box.Right > c.X - PipeWidth / 2 && box.Left < c.X + PipeWidth / 2 &&
            (box.Top < c.Y - HalfGap || box.Bottom > c.Y + HalfGap);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Session == null)
            return false;
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        bool live = Age > Warning;
        float strength = live ? 1f : 0.28f + 0.5f * Age / Warning;
        if (Variant == Well)
            DrawWell(texture, live, strength);
        else
        {
            Rectangle arena = SkyAiLayout.Arena(Session.Center);
            DrawColumn(texture, arena.Top * 16, Origin.Y - HalfGap, strength, true);
            DrawColumn(texture, Origin.Y + HalfGap, arena.Bottom * 16, strength, false);
        }
        return false;
    }

    private void DrawColumn(Texture2D texture, float top, float bottom, float strength, bool upper)
    {
        if (bottom <= top)
            return;

        Vector2 start = new Vector2(Projectile.Center.X, top) - Main.screenPosition;
        float height = bottom - top;
        Color ink = new(13, 60, 104), mint = new(184, 255, 226), cyan = new(38, 230, 255);
        void Bar(float x, float y, float width, float h, Color color) =>
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, start + new Vector2(x, y),
                new Rectangle(0, 0, 1, 1), color * strength, 0, new Vector2(.5f, 0),
                new Vector2(width, h), SpriteEffects.None);
        Bar(0, 0, PipeWidth, height, ink);
        Bar(0, 0, PipeWidth - 6, height, new Color(34, 144, 212));
        SpriteEffects flip = LockedVector.X < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        for (int i = 0; i * 28 < height; i++)
        {
            Rectangle frame = texture.Frame(1, 3, 0, (i + Age / 5) % 2);
            frame.Height = Math.Min(28, (int)(height - i * 28));
            Main.EntitySpriteDraw(texture, start + new Vector2(0, i * 28), frame,
                Color.White * (strength * .72f), 0, new Vector2(14, 0), 1, flip);
        }
        Bar(-20, 0, 4, height, mint);
        Bar(20, 0, 4, height, cyan);
        Bar(-14, 0, 3, height, cyan);
        float lip = upper ? height - 22 : 0;
        Bar(0, lip, 58, 22, ink);
        Bar(0, lip + 3, 52, 16, cyan);
        Bar(0, lip + 6, 46, 10, new Color(37, 152, 196));
        Bar(0, lip + (upper ? 15 : 3), 52, 4, mint);
        Bar(-17, lip + 3, 6, 16, mint);
    }

    private void DrawWell(Texture2D texture, bool live, float strength)
    {
        Vector2 center = Projectile.Center - Main.screenPosition;
        Rectangle pixel = new Rectangle(0, 0, 1, 1);
        Color foam = new Color(99, 242, 164) * strength;
        Color water = new Color(65, 182, 255) * strength;
        // The approach ring meets the stationary hit radius on the downbeat.
        float inner = live ? (Age - Warning) * Radius / 18f : Radius + 128 * (1 - Age / (float)Warning);
        for (int i = 0; i < 48; i++)
        {
            float angle = i * MathHelper.TwoPi / 48 + Age * 0.025f;
            Vector2 dir = angle.ToRotationVector2();
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, center + dir * inner, pixel, live ? water : Color.White * (.5f + .5f * strength),
                angle, new Vector2(0.5f), new Vector2(i % 6 == 0 ? 12 : 4, 0.14f * inner), SpriteEffects.None);
            Vector2 rim = center + dir * Radius;
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, rim, pixel, new Color(11, 42, 83) * (0.8f * strength),
                angle, new Vector2(0.5f), new Vector2(live ? 9 : 6, live ? 13 : 10), SpriteEffects.None);
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, rim, pixel, foam,
                angle, new Vector2(0.5f), new Vector2(live ? 6 : 3, live ? 13 : 9), SpriteEffects.None);
        }
        Main.EntitySpriteDraw(texture, center, texture.Frame(1, 3, 0, 2), Color.White * strength,
            0, new Vector2(14), live ? 2f : 1.25f, SpriteEffects.None);
    }
}
