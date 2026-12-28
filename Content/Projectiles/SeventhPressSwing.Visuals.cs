using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Content.Projectiles;

public partial class SeventhPressSwing
{
    private Color Furnace => Prototype ? new(58, 150, 201) : new(255, 105, 32);
    private Color Brass => Prototype ? new(169, 241, 255) : new(255, 201, 95);
    private int clicks;
    private bool whoosh, struck;

    private void Animate()
    {
        Pose pose = Stroke(Frame);
        float arm = pose.Along.ToRotation() * Gravity - MathHelper.PiOver2;
        float brace = MathHelper.SmoothStep(0, 1, Frame / (float)Impact);
        Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
            arm + Facing * MathHelper.Lerp(.23f, -.12f, brace));
        Owner.SetCompositeArmBack(true, Frame is >= 3 and < Impact
            ? Player.CompositeArmStretchAmount.Quarter : Player.CompositeArmStretchAmount.Full,
            arm + Facing * MathHelper.Lerp(2.93f, 3.25f, brace));

        int stage = Pressure / (Full / 2);
        if (stage > clicks && Frame == 0)
        {
            clicks = stage;
            SoundEngine.PlaySound(SoundID.Tink with { Pitch = Heavy ? -.35f : .14f, Volume = .57f }, pose.At(220, 48));
        }
        if (Frame >= 2 && !whoosh)
        {
            whoosh = true;
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = Heavy ? -.52f : -.06f, Volume = .57f }, Projectile.Center);
        }
        if (!Heavy || Frame < Impact || struck)
            return;
        struck = true;
        SoundEngine.PlaySound(SoundID.Item37 with { Pitch = -.46f, Volume = .78f }, landing);
        if (!clear)
            return;
        if (!Prototype)
            SoundEngine.PlaySound(SoundID.Item34 with { Pitch = -.15f, Volume = .33f }, landing);
        for (int i = 0; i < 14; i++)
        {
            Vector2 velocity = new((i % 2 == 0 ? 1 : -1) * Main.rand.NextFloat(2, 7),
                -Gravity * Main.rand.NextFloat(1, 5));
            Dust chip = Dust.NewDustPerfect(landing, !Prototype && i % 3 == 0 ? DustID.Torch : DustID.Iron,
                velocity, 30, default, Main.rand.NextFloat(.9f, 1.4f));
            chip.noGravity = Gravity < 0;
        }
    }

    // The meteor texture fades to almost nothing at its tail. For connected
    // strokes use the even middle of EnergyBeam (15 bright rows in 64), with
    // elliptical bloom whose shoulders overlap the adjacent sample.
    internal static void Ribbon(Vector2 start, Vector2 end, float width, Color core,
        float strength, float hazeWidth, Color haze, float opacity)
    {
        Vector2 delta = end - start;
        float span = delta.Length();
        if (span < .35f || strength < .005f)
            return;
        float rotation = delta.ToRotation();
        Vector2 mid = (start + end) * .5f - Main.screenPosition;
        core.A = haze.A = 0;
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D mist))
        {
            Vector2 size = new Vector2(span * 2.85f, hazeWidth * 3f) / mist.Size();
            Main.EntitySpriteDraw(mist, mid, null, haze * opacity, rotation,
                mist.Size() * .5f, size, SpriteEffects.None);
        }
        if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beam))
        {
            Rectangle strip = new(beam.Width / 2 - 6, 0, 12, beam.Height);
            Vector2 size = new((span + .24f) / strip.Width, width / 15f);
            Main.EntitySpriteDraw(beam, mid, strip, core * strength, rotation,
                strip.Size() * .5f, size, SpriteEffects.None);
        }
    }

    private void DrawArc()
    {
        bool lift = Prototype && Heavy && Frame >= Lift;
        int end = lift ? Apex : Impact;
        float time = Math.Min(Frame, end);
        float fade = Math.Clamp(1 - (Frame - end) / 3f, 0, 1);
        Pose head = Stroke(time);
        Vector2 point = head.At(275, 67), heel = head.At(200, 95);
        Color edge = Heavy && !Prototype ? new Color(255, 213, 124) : new Color(184, 223, 255);
        Color smoke = Heavy ? Furnace : Color.SteelBlue;
        const int steps = 24;
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            Pose old = Stroke(Math.Max(lift ? Lift - 1 : 0, time - 3.2f * t));
            Vector2 a = old.At(275, 67), b = old.At(200, 95);
            float tail = 1 - t * t;
            float strength = fade * tail;
            Ribbon(a, point, .75f + (Heavy ? 3.1f : 2.2f) * (1 - t),
                edge, .84f * strength, 4 + 12 * tail, smoke, .39f * strength);
            Ribbon(b, heel, .6f + 1.55f * (1 - t),
                Brass, .55f * strength, 3 + 6 * tail, Furnace, .25f * strength);
            point = a;
            heel = b;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || (uint)Projectile.owner >= Main.maxPlayers ||
            !Owner.active || Owner.heldProj != Projectile.whoAmI || !MatchingWeapon)
            return false;

        Pose pose = Stroke(Frame);
        if (Frame is >= 2 and <= Impact + 2 || (Prototype && Heavy && Frame >= Lift))
            DrawArc();
        Texture2D sprite = TextureAssets.Projectile[Type].Value;
        Color metal = Color.Lerp(lightColor, Color.White, .28f);
        SpriteEffects flip = Facing * Gravity < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        void Piece(Rectangle source, int shift)
        {
            Vector2 half = source.Size() * .5f;
            Vector2 center = pose.At(source.X + half.X, source.Y + half.Y + shift);
            Vector2 scale = new(Scale);
            if (source.X == ShaftStart)
                scale.X *= 1 + pose.Extension / source.Width;
            Main.EntitySpriteDraw(sprite, center - Main.screenPosition, source, metal,
                pose.Along.ToRotation(), half, scale, flip);
        }

        // Y < 22 contains only the two piston rods. Retract each cap along its
        // own bore and crop the rod at the housing, keeping the cap's shape.
        Piece(new Rectangle(0, 22, ShaftStart, sprite.Height - 22), 0);
        Piece(new Rectangle(ShaftStart, 22, ShaftEnd - ShaftStart, sprite.Height - 22), 0);
        Piece(new Rectangle(ShaftEnd, 22, sprite.Width - ShaftEnd, sprite.Height - 22), 0);
        float held = 1 - MathHelper.SmoothStep(0, 1, (Frame - (Heavy ? Impact : 0)) / 5f);
        for (int i = 0; i < 2; i++)
        {
            float push = MathHelper.SmoothStep(0, 1, Pressure * 2f / Full - i);
            int shift = (int)MathF.Round(8 * held * push);
            Piece(new Rectangle(210 + 14 * i, 4, 10, 18 - shift), shift);
            if (shift == 8)
                Glow(pose.At(215 + 14 * i, 16), 12, Brass, .43f);
        }
        float heat = held * Pressure / Full;
        Vector2 core = pose.At(220, 48);
        Glow(core, 18 + 38 * heat, Furnace, .23f + .65f * heat);
        Star(core, 8 + 15 * heat, Brass, .8f * heat, pose.Along.ToRotation());
        if (Heavy && clear && Frame < Impact)
        {
            Glow(landing, 29, Furnace, .47f);
            Star(landing, 15, Brass, .72f);
        }
        if (Heavy && clear && !Lifting && Frame is >= Impact and < Impact + 4)
        {
            float flash = 1 - (Frame - Impact) / 4f;
            Ribbon(pose.At(276, 66), pose.At(200, 95), 3, Brass, flash, 12, Furnace, .36f * flash);
            Star(pose.At(200, 95), 60 * flash, Prototype ? Color.Azure : Color.LightGoldenrodYellow, flash);
        }
        return false;
    }
}
