using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

internal readonly struct SpinThreadBrush
{
    private readonly Texture2D beam, band;
    private readonly Rectangle core;

    internal SpinThreadBrush(int type)
    {
        // The braid fades at its ends. Use its continuous middle for the full collision
        // span, or the white shaft of the projectile until the client loads the braid.
        bool ready = ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out beam);
        band = ready ? beam : TextureAssets.Projectile[type].Value;
        core = ready ? new Rectangle(20, 24, 216, 16) : new Rectangle(12, 4, 6, 2);
    }

    internal void Draw(Vector2 center, Vector2 axis, float reach, SpinThreadFrame frame)
    {
        float angle = axis.ToRotation();
        if (frame.Recoil > 0)
        {
            Recoil(center, axis, angle, frame.Recoil);
            return;
        }

        if (frame.Cutting)
        {
            // Both ends and the centre cut on the same frame. Never run a flash down the line.
            Strand(center, angle, reach * 2, 26, new Color(38, 9, 32));
            Strand(center, angle, reach * 2, 23, new Color(212, 26, 68));
            Strand(center, angle, reach * 2, 20, new Color(216, 236, 255));
            Strand(center, angle, reach * 2, 8, new Color(82, 72, 61, 0));
        }
        else
        {
            Weave(center, axis, angle, reach, frame);
        }

        // Only this player's actual graze sets the latch. Other immunity, including a
        // broken knot or a near miss on the crossing slash, cannot light the star.
        if (frame.SilverFlash > 0 && TailorWorld.Alive(Main.LocalPlayer) &&
            ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
        {
            Player player = Main.LocalPlayer;
            Vector2 shoulder = player.Center - Main.screenPosition + new Vector2(player.width * .5f + 10, -8);
            Main.EntitySpriteDraw(star, shoulder, null, new Color(27, 22, 57) * frame.SilverFlash,
                .24f, star.Size() * .5f, 62f / star.Width, SpriteEffects.None);
            Main.EntitySpriteDraw(star, shoulder, null, new Color(192, 231, 255, 0) * frame.SilverFlash,
                .24f, star.Size() * .5f, 44f / star.Width, SpriteEffects.None);
        }
    }

    private void Weave(Vector2 center, Vector2 axis, float angle, float reach, SpinThreadFrame frame)
    {
        Vector2 normal = new(-axis.Y, axis.X);
        float tension = frame.Tension;
        if (beam != null)
        {
            // Only drift across the silk. Longitudinal highlights could look like an incoming hit.
            float roll = MathF.Sin(frame.Age * .092f) * (1 - tension);
            Silk(center + normal * (2 * roll), angle, reach * 2, 16,
                new Color(126, 35, 84, 0) * .42f);
            Color tint = frame.Turning ? new Color(193, 72, 116) : new Color(226, 171, 202);
            for (int i = -5; i <= 5; i++)
            {
                float wave = MathF.Sin(i * 2.7f + frame.Age * .15f);
                // Include tilt and the entire feather in the 10 px half-width, clear of the graze.
                float offset = (5.6f + .7f * wave) * (1 - tension);
                Vector2 point = center + axis * (i * reach / 6);
                float tilt = wave * .006f * (1 - tension);
                for (int side = -1; side <= 1; side += 2)
                    Silk(point + normal * (side * offset), angle + side * tilt,
                        frame.Turning ? 115 : 226, 6, tint * (.67f * (1 - tension)));
            }
        }

        float width = frame.Turning ? 2 : 4 + 2 * tension;
        Strand(center, angle, reach * 2, width + 4, new Color(36, 7, 34) * .93f);
        Strand(center, angle, reach * 2, width, frame.Turning ? new Color(231, 41, 94) : new Color(255, 55, 91));
        if (!frame.Turning)
            Strand(center, angle, reach * 2, 1.5f + tension, new Color(255, 162, 170) * (.61f + .32f * tension));
    }

    private void Recoil(Vector2 center, Vector2 axis, float angle, float progress)
    {
        if (beam == null || progress >= 1) return;
        Vector2 normal = new(-axis.Y, axis.X);
        float curl = MathF.Sin(progress * MathHelper.Pi);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 tip = center + side * (axis * (60 + 180 * progress) + normal * (15 * curl));
            Silk(tip, angle + curl * .33f, 140 * (1 - progress), 10, new Color(170, 37, 84) * (1 - progress));
            Silk(tip + side * normal * (5 * curl), angle - curl * .24f,
                97 * (1 - progress), 6, new Color(213, 80, 97) * (.6f * (1 - progress)));
        }
    }

    private void Strand(Vector2 center, float angle, float length, float width, Color color) =>
        Main.EntitySpriteDraw(band, center, core, color, angle, new Vector2(core.Width, core.Height) * .5f,
            new Vector2(length / core.Width, width / core.Height), SpriteEffects.None);

    private void Silk(Vector2 center, float angle, float length, float width, Color color) =>
        Main.EntitySpriteDraw(beam, center, null, color, angle, beam.Size() * .5f,
            new Vector2(length / beam.Width, width / beam.Height), SpriteEffects.None);
}
