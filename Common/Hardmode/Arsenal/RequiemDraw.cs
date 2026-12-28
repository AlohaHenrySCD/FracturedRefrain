using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

[Autoload(Side = ModSide.Client)]
internal sealed class RequiemDraw : ModSystem
{
    private static readonly Color Blue = new(36, 119, 255);
    private static readonly Color Ice = new(104, 226, 255);
    private static readonly Color Bone = new(255, 244, 216);
    private static Asset<Texture2D> pipeParts;

    // The 34x14 pipe parts are independent of the second beat's flying lance.
    public override void Load() => pipeParts = ModContent.Request<Texture2D>(
        "FracturedRefrain/Common/Hardmode/Arsenal/RequiemDraw", AssetRequestMode.ImmediateLoad);

    public override void Unload() => pipeParts = null;

    internal static void Pipes(Vector2 at, float bearing, int beat, int left, int age)
    {
        if (!ModVfxAssets.TryGet(pipeParts, out var bone)) return;
        float fade = Math.Min(1, left / 6f);
        for (int i = 0; i < 12; i++)
        {
            float rank = i - 5.5f;
            int bank = (int)Math.Abs(rank) / 2;
            if (bank >= beat) continue;
            int delay = beat == 4 ? bank * 4 : 0;
            float attack = age < delay ? 0 : Math.Max(0, 1 - (age - delay) / 10f);
            float lift = beat == bank + 1 ? Math.Min(1, age / 5f) : 1;
            float rotation = bearing + MathHelper.Pi + rank * .24f;
            Vector2 axis = rotation.ToRotationVector2();
            Vector2 foot = at + axis * 46;
            float length = (48 - Math.Abs(rank) * 5 + 5 * attack) * (.62f + .38f * lift);
            Vector2 mouth = foot + axis * length;
            Color shade = Color.Lerp(new Color(146, 182, 223), Bone, .36f + attack * .48f) * fade;
            Main.EntitySpriteDraw(bone, foot - Main.screenPosition, new Rectangle(6, 4, 6, 6),
                shade, rotation, new Vector2(0, 3), new Vector2(length / 6, 1.3f), SpriteEffects.None);
            Main.EntitySpriteDraw(bone, foot - Main.screenPosition, new Rectangle(0, 0, 6, 14),
                shade, rotation, new Vector2(3, 7), 1f, SpriteEffects.None);
            Main.EntitySpriteDraw(bone, mouth - Main.screenPosition, new Rectangle(22, 0, 12, 14),
                shade, rotation, new Vector2(5, 7), .86f, SpriteEffects.None);
            // Leave the dark opening visible between the shaft and the breath.
            Streak(foot, mouth - axis * 4, 14, Ice, .36f * fade);
            Glow(mouth, 34 + 13 * attack, Blue, (.38f + .27f * attack) * fade);
            float wave = MathF.Sin(age * .24f + rank * 1.4f);
            Vector2 breath = mouth + axis * (14 + (beat >= 3 ? 23 : 12) * attack + 4 * wave)
                + new Vector2(-axis.Y, axis.X) * (4 * wave);
            Streak(breath, mouth + axis * 3, 21, Ice, (.45f + .36f * attack) * fade);
            if (beat >= 3)
                Star(mouth, 25 + 29 * attack, Bone, (.23f + .4f * attack + .12f * wave) * fade, rotation);
        }
    }

    internal static void SoulFire(Projectile shot)
    {
        bool cannon = shot.ai[1] == 3;
        Vector2 at = shot.Center;
        Vector2 axis = shot.rotation.ToRotationVector2();
        Vector2 side = new(-axis.Y, axis.X);
        // Two updates per tick. Grow the tail from the launch point.
        float age = 108 - shot.timeLeft;
        float length = Math.Min(cannon ? 200 : 58, age * shot.velocity.Length());
        float flash = Math.Max(0, 1 - age / 12);
        // A soft blue shadow keeps the flame visible against bright sky.
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out var bloom))
        {
            Vector2 size = cannon ? new Vector2(214, 155) : new Vector2(66, 47);
            Main.EntitySpriteDraw(bloom, at - axis * (length * .1f) - Main.screenPosition, null,
                new Color(14, 32, 78) * .46f, shot.rotation, bloom.Size() * .5f,
                size / bloom.Size(), SpriteEffects.None);
        }
        Glow(at, cannon ? 166 : 48, Blue, .35f);
        if (cannon)
        {
            // Stagger the two pairs of tongues inside the 80 px head.
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                int layer = Math.Abs(i);
                float wave = MathF.Sin(age * .19f + i * 2.3f);
                Vector2 tip = at + side * (i * 15) + axis * (34 - layer * 15 + wave * 5);
                Vector2 tail = at - axis * (length * (1 - .17f * layer + .1f * wave))
                    + side * (i * 8 + 12 * wave);
                Streak(tail, tip, layer == 2 ? 52 : 78, Blue, .54f);
                Streak(Vector2.Lerp(tail, tip, .42f), tip, 23, Ice, .5f);
            }
        }
        Vector2 front = at + axis * (cannon ? 26 : 8);
        Streak(at - axis * length, front, cannon ? 116 : 40, Ice, .48f);
        Streak(at - axis * (.42f * length), front, cannon ? 32 : 14, Bone, .35f);
        Star(front, cannon ? 108 : 38, Bone, .65f * flash, shot.rotation);
    }
}
