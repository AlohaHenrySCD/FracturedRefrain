using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Graphics.CameraModifiers;

namespace FracturedRefrain.Content.Projectiles;

public sealed class SatelliteMainBeam : SatelliteBeam
{
    internal const int Charge = 45, Duration = Charge + 24;
    protected override int Width => 68;
    protected override Vector2 Start => Projectile.Center;
    protected override bool Eligible(Player player) => true;

    public override void AI()
    {
        // Allow final hit confirmations to arrive after the visible beam ends.
        if (Age >= Duration + 15)
        {
            Projectile.Kill();
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient && Age == Charge)
            Projectile.netUpdate = true;
        if (Main.netMode != NetmodeID.Server && (Age == 0 || Age == Charge))
            SoundEngine.PlaySound(Age == 0 ? SoundID.MaxMana : SoundID.Item122, Start);
        if (Main.netMode != NetmodeID.Server && Age >= Charge && Age < Duration)
        {
            if (Age == Charge)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(Start, Vector2.UnitX, 9, 8, 18, 2800));
            for (int i = 0; i < 3; i++)
                Dust.NewDustPerfect(Start, DustID.Torch, Projectile.velocity.RotatedByRandom(0.9) *
                    Main.rand.NextFloat(4, 15), Alpha: 72, Scale: 1.25f).noGravity = true;
        }
        CheckHits(Age >= Charge && Age < Duration);
        Projectile.ai[2]++;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Age > Duration)
            return false;
        if (Age <= Charge)
        {
            Beam(Width, Color.Red * 0.18f);
            Beam(8, Color.Red);
            Beam(2, Color.White);
            Texture2D ring = TextureAssets.Projectile[Type].Value;
            Main.spriteBatch.Draw(ring, Start - Main.screenPosition, null, Color.White, Age * 0.06f,
                ring.Size() / 2, 2f - Age / (float)Charge, SpriteEffects.None, 0);
            float radius = 60 - 36 * Age / (float)Charge;
            for (int i = 0; i < 32; i++)
            {
                float angle = i * MathHelper.TwoPi / 32 - Age * 0.05f;
                Vector2 point = Start + angle.ToRotationVector2() * radius;
                Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, point - Main.screenPosition, new Rectangle(0, 0, 1, 1),
                    new Color(40, 230, 255), angle, new Vector2(0.5f), new Vector2(3, radius * 0.16f), SpriteEffects.None, 0);
            }
        }
        else
        {
            Beam(Width * 2, Color.OrangeRed * 0.32f);
            Beam(Width, Color.Red);
            Beam(30, Color.White);
        }
        return false;
    }
}
