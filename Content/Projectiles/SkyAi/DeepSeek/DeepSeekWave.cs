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
    private readonly byte[] hits = new byte[32];
    private int Warning => Variant == Well ? 36 : 30;
    private int Duration => Variant == Well ? 18 : 96;
    private int HalfGap => Variant == Narrow ? 96 : 128;
    public override SkyAiKind Kind => SkyAiKind.DeepSeek;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 3;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.aiStyle = -1;
        Projectile.timeLeft = 127;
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
        return box.Right > c.X - 12 && box.Left < c.X + 12 &&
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
            DrawColumn(texture, arena.Top * 16, Origin.Y - HalfGap, strength, live);
            DrawColumn(texture, Origin.Y + HalfGap, arena.Bottom * 16, strength, live);
        }
        return false;
    }

    private void DrawColumn(Texture2D texture, float top, float bottom, float strength, bool live)
    {
        if (bottom <= top)
            return;

        Vector2 start = new Vector2(Projectile.Center.X, top) - Main.screenPosition;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1),
            new Color(64, 159, 249) * (strength * 0.65f), 0, new Vector2(0.5f, 0),
            new Vector2(24, bottom - top), SpriteEffects.None);
        SpriteEffects flip = LockedVector.X < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        for (int i = 0; top + i * 28 < bottom; i++)
        {
            Rectangle frame = texture.Frame(1, 3, 0, (i + Age / 5) % 2);
            frame.Height = Math.Min(28, (int)(bottom - top - i * 28));
            Main.EntitySpriteDraw(texture, start + new Vector2(0, i * 28), frame,
                (live ? Color.White : Color.LightCyan) * strength, 0, new Vector2(14, 0), 1, flip);
        }
    }

    private void DrawWell(Texture2D texture, bool live, float strength)
    {
        Vector2 center = Projectile.Center - Main.screenPosition;
        Rectangle pixel = new Rectangle(0, 0, 1, 1);
        Color foam = new Color(99, 242, 164) * strength;
        Color water = new Color(65, 182, 255) * strength;
        float inner = live ? (Age - Warning) * Radius / 18f : (Warning - Age) * Radius / 36f;
        for (int i = 0; i < 48; i++)
        {
            float angle = i * MathHelper.TwoPi / 48 + Age * 0.025f;
            Vector2 dir = angle.ToRotationVector2();
            Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, center + dir * inner, pixel, water,
                angle, new Vector2(0.5f), new Vector2(5, 0.14f * inner), SpriteEffects.None);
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
