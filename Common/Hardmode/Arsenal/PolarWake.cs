using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;
using static FracturedRefrain.Common.Hardmode.WeaponTrace;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

// Both draws run inside the client projectile hooks. The snow stays at the
// landing site, including while the whale is in the air and the ice is rising.
internal static class PolarWake
{
    internal static void Snow(Vector2 landing, int age, int side, float power)
    {
        float wind = MathF.Sin(age * .16f);
        Vector2 drift = new(side * (16 + 8 * wind), 29);
        for (int i = 0; i < 14; i++)
        {
            bool near = i % 3 == 0;
            float phase = (age * (near ? .078f : .046f) + i * .618f) % 1;
            float fade = MathF.Sin(phase * MathHelper.Pi) * power;
            float x = ((i * 67) % 193 - 96) + drift.X * (phase - .5f) * 3;
            Vector2 at = landing + new Vector2(x, -147 + phase * 195);
            Streak(at - drift * (near ? 1 : .52f), at, near ? 8 : 5, near ? Frost : Surf, fade * .74f);
            if (near) Star(at, 16, Frost, fade * .68f, phase * 2);
        }
        for (int i = 0; i < 2; i++)
        {
            float flow = (age * .055f + i * .5f) % 1;
            Vector2 at = landing + new Vector2(side * (flow - .5f) * 124, 6 + 12 * wind);
            Streak(at - Vector2.UnitX * (side * 84), at + Vector2.UnitX * (side * 62),
                36, Surf, .38f * power * MathF.Sin(flow * MathHelper.Pi));
        }
    }

    internal static void Whale(Projectile p, int side, int age)
    {
        Vector2 aim = p.rotation.ToRotationVector2();
        Vector2 up = new Vector2(aim.Y, -aim.X) * side;
        Vector2 body = p.Center;
        float flick = MathF.Sin(age * .34f);
        Vector2 tail = body - aim * 52 + up * (flick * 12);
        Vector2 nose = body + aim * 51;
        Streak(tail - aim * 45, nose, 64, Surf, .42f);
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 fin = tail - aim * (16 + 6 * flick) + up * (i * 23);
            Streak(fin, tail + aim * 16, 22, Frost, .77f);
            Streak(fin - aim * 26, fin, 9, Surf, .58f);
        }

        var whale = TextureAssets.Projectile[ModContent.ProjectileType<TidalWave>()].Value;
        Main.EntitySpriteDraw(whale, body - Main.screenPosition, null, Color.LightCyan * .85f,
            p.rotation, whale.Size() * .5f, new Vector2(108, 66) / whale.Size(),
            side < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None);
        Vector2 blow = body + up * 19 + aim * 12;
        Streak(tail + up * 7, blow, 15, Frost, .65f);
        if (age is >= 6 and <= 14)
        {
            float crest = MathF.Sin((age - 6) * MathHelper.Pi / 8);
            for (int i = -1; i <= 1; i += 2)
                Streak(blow, blow + up * (38 * crest) + aim * (i * 13), 11, Frost, .72f * crest);
        }
        Star(body + aim * 28 + up * 6, 26, Brass, .68f, p.rotation);
    }
}
