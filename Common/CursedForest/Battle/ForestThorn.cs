using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// Projectile.Center stays at the baited point. Velocity holds the locked unit direction.
// The negative age is the whole warning, including the harmless, emerging tip.
public sealed class ForestThorn : ModProjectile
{
    private const float Reach = 1380, Width = 30;
    private const int Withdraw = 29, Finish = 46;
    private int Age => (int)Projectile.ai[2];
    private Vector2 Root => Projectile.Center - Projectile.velocity * (Reach / 2);
    private float Length => Age < 0 ? Math.Max(0, 18 + Age) * 4 :
        MathHelper.Lerp(72, Reach, Math.Min(1, Age / 14f)) * Math.Min(1, (Finish - Age) / (float)(Finish - Withdraw));

    private bool Attached => (uint)Projectile.ai[0] < Main.maxNPCs &&
        Main.npc[(int)Projectile.ai[0]] is { active: true, ModNPC: HangingMan boss } &&
        boss.HoldsThorns(Projectile.ai[1]);

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.WoodenArrowFriendly}";
    public override string LocalizationCategory => "ForestBattle.Projectiles";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = (int)Reach;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.aiStyle = -1;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 130;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanCutTiles() => false;
    public override bool? CanDamage() => Age >= 0 && Age < Finish && Attached ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float at = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Root, Root + Projectile.velocity * Length, Width, ref at);
    }

    public override void AI()
    {
        Projectile.ai[2]++;
        if (Age >= Finish || (!Attached && Main.netMode != NetmodeID.MultiplayerClient))
        {
            Projectile.Kill();
            return;
        }
        if (Age == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.netUpdate = true;
        if (Main.netMode == NetmodeID.Server || !Attached)
            return;
        if (Age == -22)
            SoundEngine.PlaySound(SoundID.Grass with { Pitch = -.6f }, Projectile.Center);
        if (Age == 1)
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = .65f, Pitch = -.35f }, Projectile.Center);
        if (Age is > 0 and <= 14)
            Dust.NewDustPerfect(Root + Projectile.velocity * Length, DustID.WoodFurniture,
                -Projectile.velocity * 8).noGravity = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || !Attached || Age >= Finish)
            return false;
        SpriteBatch batch = Main.spriteBatch;
        Vector2 root = Root - Main.screenPosition;
        Vector2 dir = Projectile.velocity, side = new(-dir.Y, dir.X);
        Color sap = new(255, 97, 126), edge = new(255, 225, 176);
        if (Age < 0)
        {
            float tight = Math.Clamp(1 + Age / 52f, 0, 1);
            Vector2 far = root + dir * Reach;
            ForestInk.Line(batch, root, far, Width, sap * (.09f + tight * .15f));
            ForestInk.Guide(batch, root, far, sap, tight);
            ForestInk.Line(batch, root + side * 28, root - side * 28, 5, edge);
        }
        float length = Length;
        if (length <= 0)
            return false;
        Vector2 tip = root + dir * length;
        Vector2 neck = tip - dir * Math.Min(length, 43);
        ForestInk.Line(batch, root, neck, Width + 4, new Color(44, 16, 39));
        ForestInk.Line(batch, root, neck, Width, new Color(147, 48, 69));
        ForestInk.Line(batch, root, neck, Width - 8, new Color(73, 31, 50));
        ForestInk.Line(batch, root - side * 11, neck - side * 11, 3, sap);
        for (int i = 0; i < 8; i++)
        {
            Vector2 a = Vector2.Lerp(neck, tip, i / 8f);
            Vector2 b = Vector2.Lerp(neck, tip, (i + 1) / 8f);
            ForestInk.Line(batch, a, b, Width - 3.8f * i, sap);
        }
        ForestInk.Line(batch, neck, tip, 3, edge);
        for (int i = 1; i * 46 < length - 42; i++)
        {
            Vector2 b = tip - dir * (i * 46);
            Vector2 offset = side * (i % 2 == 0 ? 1 : -1);
            ForestInk.Line(batch, b - dir * 32, b + offset * 11, 4, sap);
            ForestInk.Line(batch, b - dir * 9 + offset * 8, b + dir * 18 + offset * 17, 3, edge);
        }
        return false;
    }
}

internal static class ForestInk
{
    internal static void Line(SpriteBatch batch, Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 delta = b - a;
        if (width <= 0 || delta.LengthSquared() < .01f)
            return;
        batch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), color,
            delta.ToRotation(), new Vector2(0, .5f), new Vector2(delta.Length() + .5f, width), SpriteEffects.None, 0);
    }

    internal static void Guide(SpriteBatch batch, Vector2 a, Vector2 b, Color color, float charge)
    {
        float length = Vector2.Distance(a, b);
        if (length < 1)
            return;
        Vector2 axis = (b - a) / length;
        Vector2 side = new(-axis.Y, axis.X);
        Line(batch, a, b, 5, new Color(35, 13, 38) * .8f);
        Line(batch, a, b, 2, color);
        float first = Math.Min(length * .8f, 24 + 88 * charge);
        for (float d = first; length > 20 && d < length; d += 88)
        {
            Vector2 peak = a + axis * d;
            Vector2 basePoint = peak - 15 * axis;
            Color glow = Color.Lerp(color, Color.White, charge);
            Line(batch, basePoint + side * 7, peak, 3, glow);
            Line(batch, basePoint - side * 7, peak, 3, glow);
        }
    }
}
