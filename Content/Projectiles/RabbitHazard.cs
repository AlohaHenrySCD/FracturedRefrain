using System;
using FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class RabbitHazard : ModProjectile
{
    internal enum Mechanism { Needle, Dial, Hands }
    internal const int SweepDuration = 126, DialWarning = 32;
    public override string LocalizationCategory => "ClockworkRabbit.Projectiles";

    // ai[0..1] identify the encounter. Reserve 256 ticks per shape for late joiners.
    internal const int Stride = 256;
    private Mechanism Shape => (Mechanism)((int)Projectile.ai[2] / Stride);
    private int Age => (int)Projectile.ai[2] % Stride;
    private int Warning => Shape switch { Mechanism.Needle => 33, Mechanism.Dial => DialWarning, _ => 42 };
    private int Lifetime => Shape switch { Mechanism.Needle => 41, Mechanism.Dial => DialWarning + 10, _ => SweepDuration };
    private bool Armed => Age >= Warning && Age < Lifetime;
    private int Segments => Shape switch { Mechanism.Needle => 1, Mechanism.Dial => 48, _ => 2 };

    private Vector2 Point(int i) => Projectile.Center + (i * MathHelper.TwoPi / Segments).ToRotationVector2() * 108;

    private (Vector2 Start, Vector2 End) Line(int index)
    {
        if (Shape == Mechanism.Needle)
            return (Projectile.Center + Vector2.UnitY * 24, Projectile.Center - Vector2.UnitY * 210);
        if (Shape == Mechanism.Dial)
            return (Point(index), Point(index + 1));

        float turn = Math.Max(0, Age - Warning) * MathHelper.Pi / (SweepDuration - Warning);
        Vector2 dir = (turn + index * MathHelper.Pi).ToRotationVector2();
        return (Projectile.Center + dir * 48, Projectile.Center + dir * (index == 0 ? 420 : 300));
    }

    private const float Width = 10;

    private bool ValidOwner => (uint)Projectile.ai[0] < Main.maxNPCs &&
        Main.npc[(int)Projectile.ai[0]] is { active: true, ModNPC: ClockworkRabbitBoss boss } npc &&
        npc.ai[3] == Projectile.ai[1] && boss.Fighting;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 600;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.aiStyle = -1;
        Projectile.penetrate = -1;
        Projectile.ignoreWater = Projectile.hostile = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.timeLeft = SweepDuration + 1;
    }

    public override void AI()
    {
        Projectile.ai[2]++;
        if ((!ValidOwner || Age >= Lifetime) && Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.Kill();
    }

    public override bool? CanDamage() => ValidOwner && Armed ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        for (int i = 0; i < Segments; i++)
        {
            var (start, end) = Line(i);
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, Width, ref distance))
                return true;
        }
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || !ValidOwner || Age >= Lifetime)
            return false;
        if (Shape != Mechanism.Needle)
        {
            DrawWatch();
            return false;
        }

        float width = Armed ? Width : 2 + 2f * Age / Warning;
        var (start, end) = Line(0);
        RabbitWatchBrush brush = new(Main.spriteBatch, TextureAssets.Projectile[Type].Value);
        void Stroke(Vector2 from, Vector2 to, float size, Color color)
        {
            Vector2 delta = to - from;
            brush.Band(from - Main.screenPosition, delta.ToRotation(), delta.Length(), size, color);
        }
        Stroke(start, end, width + 3, Color.Black * 0.7f);
        Stroke(start, end, width, Armed ? Color.OrangeRed : Color.Gold);
        if (Armed)
            Stroke(start, end, 3, Color.White);
        else
            Stroke(start, Vector2.Lerp(start, end, Age / (float)Warning), 2, Color.White);
        return false;
    }
}
