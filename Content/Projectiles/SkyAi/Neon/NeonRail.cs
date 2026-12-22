using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.Neon;

public sealed class NeonRail : SkyAiProjectile
{
    public override SkyAiKind Kind => SkyAiKind.Neon;
    internal const int Warning = 36;
    private const int Duration = 12;
    private const int Width = 24;

    private readonly bool[] hit = new bool[Main.maxPlayers];

    // Age counts updates including this one. Damage() runs after AI on the victim's machine.
    private bool Firing => Age > Warning && Age <= Warning + Duration;
    private int HalfLength => 8 * (LockedVector.X != 0 ?
        SkyAiLayout.Arena(Session.Center).Width : SkyAiLayout.Arena(Session.Center).Height);
    private Vector2 Start => Origin - LockedVector * HalfLength;
    private Vector2 End => Origin + LockedVector * HalfLength;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 3;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        Projectile.aiStyle = -1;
        Projectile.width = Projectile.height = 8;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.friendly = Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Warning + Duration + 1;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        if (++Age > Warning + Duration)
        {
            Projectile.Kill();
            return;
        }
        Projectile.frame = Firing ? 2 : Age > Warning - 10 ? 1 : 0;
        if (Main.netMode == NetmodeID.Server || Variant != 0)
            return;
        if (Age == Warning - 9)
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.65f, Volume = 0.5f }, Origin);
        if (Age == Warning + 1)
            SoundEngine.PlaySound(SoundID.Item33 with { Pitch = -0.2f, Volume = 0.85f }, Origin);
    }

    public override bool? CanDamage() => Firing ? null : false;
    protected override bool AllowsHit(Player player) => Firing && !hit[player.whoAmI];
    public override void OnHitPlayer(Player target, Player.HurtInfo info) => hit[target.whoAmI] = true;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        return Firing && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Start, End, Width, ref distance);
    }

    internal static void Strip(SpriteBatch batch, Vector2 start, Vector2 axis, float length, float width, Color color) =>
        batch.Draw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1), color, axis.ToRotation(),
            new Vector2(0, 0.5f), new Vector2(length, width), SpriteEffects.None, 0);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Session == null)
            return false;
        SpriteBatch batch = Main.spriteBatch;
        Vector2 start = Start - Main.screenPosition;
        Vector2 axis = LockedVector, normal = new(-axis.Y, axis.X);
        int length = HalfLength * 2;
        Color color = Variant % 2 == 0 ? new Color(185, 163, 255) : new Color(255, 157, 218);
        if (Firing)
        {
            Strip(batch, start, axis, length, Width + 12, color * 0.18f);
            Strip(batch, start, axis, length, Width, color);
            Strip(batch, start, axis, length, 12, Color.White);
        }
        else
        {
            float charge = Age / (float)Warning;
            Strip(batch, start, axis, length, Width, new Color(21, 19, 47) * (0.3f + charge * 0.3f));
            for (int sign = -1; sign <= 1; sign += 2)
                Strip(batch, start + normal * (sign * 11), axis, length, 2, color * (0.5f + charge * 0.5f));
            Strip(batch, start, axis, length, 2, Color.Lerp(color, Color.White, charge));
        }

        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Rectangle frame = texture.Frame(1, 3, 0, Projectile.frame);
        for (int i = 0; i <= 2; i++)
            batch.Draw(texture, start + axis * (i * HalfLength), frame, Color.White, axis.ToRotation(),
                frame.Size() / 2, 1, SpriteEffects.None, 0);
        return false;
    }
}
