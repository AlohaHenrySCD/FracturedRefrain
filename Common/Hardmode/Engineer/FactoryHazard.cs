using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Engineer;

// The server picks a fixed world point. Both the telegraph and every damage
// rectangle are computed from that anchor and the same synced age.
public abstract class FactoryHazard : ModProjectile
{
    public override string LocalizationCategory => "Engineer.Projectiles";
    internal abstract int Side { get; }
    protected abstract int Warning { get; }
    protected abstract int Duration { get; }
    protected int Age => (int)Projectile.ai[2];
    internal HaloTiming Halo => new(Age, Warning, Duration);
    protected Point Anchor => Projectile.Center.ToPoint();
    protected ChiefEngineer Boss => ChiefEngineer.Resolve((int)Projectile.ai[0], (int)Projectile.ai[1]);
    private bool Active => Boss?.Working(Side) == true;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.hostile = Projectile.netImportant = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Duration + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age > Warning && Age <= Duration && Active ? null : false;

    public override void AI()
    {
        ++Projectile.ai[2];
        if (Age > Duration || (!Active && Main.netMode != NetmodeID.MultiplayerClient))
        {
            Projectile.Kill();
            return;
        }
        if (Age == Warning + 1 && Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.netUpdate = true;
        if (Main.netMode != NetmodeID.Server && Active)
            PlayCue();
    }

    protected abstract void PlayCue();
    protected abstract void Draw();
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && Age <= Duration && Active) Draw();
        return false;
    }

    protected const string Art = "FracturedRefrain/Common/Hardmode/Engineer/";

    protected static void Paint(Texture2D texture, Rectangle area, SpriteEffects flip = SpriteEffects.None)
    {
        area.Offset(-(int)Main.screenPosition.X, -(int)Main.screenPosition.Y);
        Main.spriteBatch.Draw(texture, area, null, Color.White, 0, Vector2.Zero, flip, 0);
    }

    // Clip the final tile so the preview ends exactly at the damage boundary.
    protected static void Strip(Texture2D texture, int x, int y, int length, Color tint, bool vertical = false)
    {
        x -= (int)Main.screenPosition.X;
        y -= (int)Main.screenPosition.Y;
        for (int offset = 0; offset < length; offset += texture.Width)
        {
            Rectangle source = new(0, 0, System.Math.Min(texture.Width, length - offset), texture.Height);
            Vector2 position = vertical ? new(x + texture.Height, y + offset) : new(x + offset, y);
            Main.spriteBatch.Draw(texture, position, source, tint, vertical ? MathHelper.PiOver2 : 0,
                Vector2.Zero, 1f, SpriteEffects.None, 0);
        }
    }
}

public sealed class LiveRail : FactoryHazard
{
    internal override int Side => ChiefEngineer.Rail;
    protected override int Warning => 72;
    protected override int Duration => Warning + 30;
    private const int HalfGap = 4 * 16, Span = 64 * 16;

    internal bool Vertical => Projectile.velocity.Y != 0;
    private Rectangle Rail(bool first)
    {
        int offset = first ? -Span : HalfGap;
        return Vertical
            ? new Rectangle(Anchor.X - 10, Anchor.Y + offset, 20, Span - HalfGap)
            : new Rectangle(Anchor.X + offset, Anchor.Y - 10, Span - HalfGap, 20);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Rail(true).Intersects(targetHitbox) || Rail(false).Intersects(targetHitbox);

    protected override void PlayCue()
    {
        if (Age == 1) SoundEngine.PlaySound(SoundID.Item93, Projectile.Center);
        if (Age == Warning + 1) SoundEngine.PlaySound(SoundID.Item33, Projectile.Center);
    }

    protected override void Draw()
    {
        DrawRail(Rail(true), true);
        DrawRail(Rail(false), false);
    }

    private void DrawRail(Rectangle area, bool first)
    {
        bool live = Age > Warning;
        var rail = TextureAssets.Projectile[Type].Value;
        Strip(rail, area.X, area.Y, Vertical ? area.Height : area.Width,
            Color.White * (live ? 1f : .3f + .35f * Age / Warning), Vertical);
        var stop = ModContent.Request<Texture2D>(Art + "RailStop", AssetRequestMode.ImmediateLoad).Value;
        Vector2 along = Vertical ? Vector2.UnitY : Vector2.UnitX;
        if (live) Arc(first ? -along : along, first ? 0f : 3.1f, stop.Width);
        Vector2 end = Anchor.ToVector2() + along * ((first ? -1 : 1) * (HalfGap + stop.Width / 2));
        Main.spriteBatch.Draw(stop, end - Main.screenPosition, null, Color.White,
            Vertical ? MathHelper.PiOver2 : 0, stop.Size() / 2, 1, SpriteEffects.None, 0);
    }

    private void Arc(Vector2 axis, float offset, int stopWidth)
    {
        // Start at the outside lip of each insulator. Even the forks only
        // advance away from the gap, on either orientation of the rail.
        Vector2 center = Anchor.ToVector2() - Main.screenPosition;
        Vector2 normal = new(-axis.Y, axis.X);
        Vector2 start = center + axis * (HalfGap + stopWidth);
        Vector2 end = center + axis * Span;
        float flash = Math.Max(0, 1 - (Age - Warning - 1) / 8f);
        EngineerFX.Line(start, end, 20, Color.DeepSkyBlue * (.15f + flash * .32f));
        EngineerFX.Star(start, Math.Min(stopWidth, 9 + 19 * flash), Color.Cyan * .75f);
        Vector2 previous = start;
        for (int i = 1; i <= 32; i++)
        {
            float phase = i * 19.31f + Age / 2 * 4.17f + offset;
            Vector2 point = Vector2.Lerp(start, end, i / 32f) + normal * (MathF.Sin(phase * 4.7f) * 8);
            EngineerFX.Line(previous, point, 6, Color.Cyan * .5f);
            EngineerFX.Line(previous, point, 2, Color.White * .85f);
            if (i % 5 == 2 && i < 31)
            {
                Vector2 flare = normal * (MathF.Cos(phase) * (14 + flash * 12));
                Vector2 joint = point + axis * 15 + flare;
                EngineerFX.Line(point, joint, 2, Color.LightCyan * .7f);
                EngineerFX.Line(joint, point + axis * 38 + flare * .7f, 1, Color.Cyan * .5f);
            }
            previous = point;
        }
    }
}

public sealed class DropHammer : FactoryHazard
{
    internal override int Side => ChiefEngineer.Hammer;
    protected override int Warning => 54;
    internal int Impact => Warning + 12;
    protected override int Duration => Impact + 54;
    private const int Width = 112, Fall = 288;
    private Rectangle Hammer => new(Anchor.X - Width / 2,
        Anchor.Y - Width - Fall + Fall * System.Math.Clamp(Age - Warning, 0, 12) / 12, Width, Width);

    private Rectangle Wave(int sign) =>
        new(Anchor.X + sign * (Age - Impact) * 17 - 28, Anchor.Y - 44, 56, 44);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Age <= Impact ? Hammer.Intersects(targetHitbox)
                      : Wave(-1).Intersects(targetHitbox) || Wave(1).Intersects(targetHitbox);

    protected override void PlayCue()
    {
        if (Age == 1) SoundEngine.PlaySound(SoundID.Item37, Projectile.Center);
        if (Age == Impact) SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);
    }

    protected override void Draw()
    {
        if (Age >= Impact) DrawImpact(Age - Impact);
        if (Age <= Impact)
        {
            var stripe = ModContent.Request<Texture2D>(Art + "WarningStripe", AssetRequestMode.ImmediateLoad).Value;
            int x = Anchor.X - Width / 2, y = Anchor.Y - Fall - Width;
            Color tint = Color.White * (Age % 15 < 8 ? 1f : .75f);
            var head = TextureAssets.Projectile[Type].Value;
            for (int lag = Math.Min(Age - Warning, 4); lag > 0; lag--)
            {
                Rectangle shadow = Hammer;
                shadow.Offset(-(int)Main.screenPosition.X, -(int)Main.screenPosition.Y - lag * Fall / 12);
                Main.spriteBatch.Draw(head, shadow, Color.Orange * (.08f * (5 - lag)));
            }
            Paint(head, Hammer);
            Strip(stripe, x, y, Width, tint);
            Strip(stripe, x, Anchor.Y - stripe.Height, Width, tint);
            Strip(stripe, x, y, Fall + Width, tint, vertical: true);
            Strip(stripe, x + Width - stripe.Height, y, Fall + Width, tint, vertical: true);
            return;
        }
        var wave = ModContent.Request<Texture2D>(Art + "ImpactWave", AssetRequestMode.ImmediateLoad).Value;
        Paint(wave, Wave(-1), SpriteEffects.FlipHorizontally);
        Paint(wave, Wave(1));
        WaveSparks(-1);
        WaveSparks(1);
    }

    private void DrawImpact(int elapsed)
    {
        if (elapsed >= 18) return;
        Vector2 center = Anchor.ToVector2() - Main.screenPosition;
        float strength = 1 - elapsed / 18f;
        float reach = 38 + elapsed * 9;
        Vector2 previous = center + Vector2.UnitX * reach;
        for (int i = 1; i <= 32; i++)
        {
            Vector2 point = center + (i * MathHelper.TwoPi / 32).ToRotationVector2() * new Vector2(reach, reach * .14f);
            EngineerFX.Line(previous, point, 1 + 4 * strength, Color.Orange * strength);
            previous = point;
        }
        EngineerFX.Glow(center, 76, Color.OrangeRed * (strength * strength));
        // A fixed set of ballistic streaks, independent of draw rate.
        for (int i = 0; i < 20; i++)
        {
            float angle = -.2f - i * (MathHelper.Pi - .4f) / 19;
            Vector2 velocity = angle.ToRotationVector2() * (5 + i * 7 % 9);
            Vector2 tip = center + velocity * (elapsed + 1) + Vector2.UnitY * (.23f * elapsed * elapsed);
            Vector2 tail = tip - (velocity + Vector2.UnitY * (.46f * elapsed)) * strength;
            EngineerFX.Line(tail, tip, 2 + i % 2, (i % 3 == 0 ? Color.OrangeRed : Color.Gold) * strength);
        }
    }

    private void WaveSparks(int sign)
    {
        Vector2 front = Wave(sign).Center.ToVector2() - Main.screenPosition;
        EngineerFX.Glow(front, 28, Color.OrangeRed * .55f);
        float t = (Age + sign * 2) % 6 / 6f;
        Vector2 fleck = front + new Vector2(sign * (12 - 38 * t), -24 * MathF.Sin(t * MathHelper.Pi));
        EngineerFX.Line(fleck + new Vector2(sign * 7, 5), fleck, 3, Color.Gold * (1 - t));
    }
}
