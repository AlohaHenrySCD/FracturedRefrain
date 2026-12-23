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

    private bool Vertical => Projectile.velocity.Y != 0;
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
        Vector2 end = Anchor.ToVector2() + along * ((first ? -1 : 1) * (HalfGap + stop.Width / 2));
        Main.spriteBatch.Draw(stop, end - Main.screenPosition, null, Color.White,
            Vertical ? MathHelper.PiOver2 : 0, stop.Size() / 2, 1, SpriteEffects.None, 0);
    }
}

public sealed class DropHammer : FactoryHazard
{
    internal override int Side => ChiefEngineer.Hammer;
    protected override int Warning => 54;
    private int Impact => Warning + 12;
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
        if (Age <= Impact)
        {
            var stripe = ModContent.Request<Texture2D>(Art + "WarningStripe", AssetRequestMode.ImmediateLoad).Value;
            int x = Anchor.X - Width / 2, y = Anchor.Y - Fall - Width;
            Color tint = Color.White * (Age % 15 < 8 ? 1f : .75f);
            Paint(TextureAssets.Projectile[Type].Value, Hammer);
            Strip(stripe, x, y, Width, tint);
            Strip(stripe, x, Anchor.Y - stripe.Height, Width, tint);
            Strip(stripe, x, y, Fall + Width, tint, vertical: true);
            Strip(stripe, x + Width - stripe.Height, y, Fall + Width, tint, vertical: true);
            return;
        }
        var wave = ModContent.Request<Texture2D>(Art + "ImpactWave", AssetRequestMode.ImmediateLoad).Value;
        Paint(wave, Wave(-1), SpriteEffects.FlipHorizontally);
        Paint(wave, Wave(1));
    }
}
