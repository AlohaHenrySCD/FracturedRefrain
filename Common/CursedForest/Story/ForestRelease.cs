using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

// A witness to the last cut sees this once. The ending and the gift are independent of the animation.
internal static class ForestRelease
{
    private const string Art = "FracturedRefrain/Common/CursedForest/Story/";
    private const int Bloom = 58, Drift = 76, Catch = 136, Knees = 165, Rise = 189, Offer = 236, End = 288;
    private static readonly Color Mint = new(77, 255, 172, 0);
    private static readonly Color Ivory = new(255, 245, 179, 0);
    private static Asset<Texture2D> heart, leaf;
    private static int age = -1, facing;
    private static Vector2 Core => Feet(Root, Floor - 5) - Vector2.UnitY * 29;

    internal static void Begin()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        age = 0;
        facing = Main.LocalPlayer.Center.X > Feet(Mask).X ? 1 : -1;
    }

    internal static void Reset()
    {
        age = -1;
        heart = leaf = null;
    }

    internal static void Tick()
    {
        if (age < 0 || Main.netMode == NetmodeID.Server)
            return;
        if (++age >= End)
        {
            Reset();
            return;
        }

        Vector2 hand = Feet(Mask) + new Vector2(43 * facing, -40 + 25 * Kneel);
        Vector2 light = Flight(age, Core, hand);
        float green = Ease(age, 4, Bloom);
        Lighting.AddLight(light, new Vector3(.72f - green * .42f, .27f + green * .65f, .29f + green * .26f)
            * (1 - Ease(age, Offer, End)));
        if (age == Bloom)
            SoundEngine.PlaySound(SoundID.Item4 with { Volume = .5f, Pitch = -.32f }, Core);
        if (age == Knees)
            SoundEngine.PlaySound(SoundID.Dig with { Volume = .34f, Pitch = -.55f }, Feet(Mask));
        if (age == Offer)
            SoundEngine.PlaySound(SoundID.Item35 with { Volume = .48f, Pitch = .19f }, hand);
    }

    private static float Ease(float t, float start, float end) =>
        MathHelper.SmoothStep(0, 1, Math.Clamp((t - start) / (end - start), 0, 1));

    // Echo the collapse at 20% health. Let his weight stay on his knees for a beat.
    private static float Kneel => Ease(age, Catch + 9, Knees) * (1 - Ease(age, Rise, Offer));

    internal static bool Draw(SpriteBatch batch, Vector2 screenPos, NPC npc)
    {
        if (age < 0 || Main.netMode == NetmodeID.Server)
            return false;

        float kneel = Kneel;
        float idle = .54f * Math.Clamp((320 - npc.Distance(Main.LocalPlayer.Center)) / 220, 0, 1);
        float reach = MathHelper.Lerp(idle, .79f, Ease(age, Drift, Catch - 8));
        reach = MathHelper.Lerp(reach - .41f * kneel, 1, Ease(age, Rise + 14, Offer));
        reach = MathHelper.Lerp(reach, idle, Ease(age, End - 16, End));
        Vector2 palm = ForestPuppet.Draw(batch, npc.Bottom - screenPos - Vector2.UnitY * 26, facing, .45f, 0,
            .25f * (1 - Ease(age, Rise, Offer)) + .56f * kneel, 0, reach, 0, 0, 0, kneel: kneel);

        Vector2 core = Core - screenPos;
        if (age < Bloom)
            DrawWisps(batch, core);
        if (age > Bloom - 10)
            DrawLeaf(batch, core, palm);
        return true;
    }

    private static Vector2 Wisp(float t, int i, Vector2 core)
    {
        float p = Math.Clamp((t - 6) / (Bloom - 6), 0, 1);
        float angle = i * MathHelper.TwoPi / 3 - 2.4f + 2.15f * p;
        return core - Vector2.UnitY * (28 * Ease(p, 0, 1))
            + angle.ToRotationVector2() * new Vector2(68, 49) * MathF.Sin(MathF.PI * p);
    }

    private static void DrawWisps(SpriteBatch batch, Vector2 core)
    {
        float close = Ease(age, 8, 31);
        if (close < 1)
        {
            Texture2D art = (heart ??= ModContent.Request<Texture2D>(Art + "ForestHeart")).Value;
            float beat = .86f + .12f * MathF.Sin(age * .22f);
            Glow(batch, core, 1.45f, new Color(255, 132, 65, 0) * (.66f * (1 - close)));
            batch.Draw(art, core, null, Color.White * (1 - close), 0, art.Size() * .5f,
                beat * (1 - close), SpriteEffects.None, 0);
        }
        if (age <= 6)
            return;

        float fade = 1 - Ease(age, Bloom - 8, Bloom);
        Color tint = Color.Lerp(new Color(255, 157, 63, 0), Mint, Ease(age, 13, 49)) * fade;
        for (int i = 0; i < 3; ++i)
        {
            Vector2 tip = Wisp(age, i, core);
            Vector2 next = tip;
            for (int k = 1; k <= 14; ++k)
            {
                Vector2 p = Wisp(age - k, i, core);
                Thread(batch, next, p, tint * (1 - k / 15f));
                next = p;
            }
            Glow(batch, tip, .61f, tint * .83f);
            Star(batch, tip, .19f, Ivory * fade);
        }
    }

    private static Vector2 Flight(float t, Vector2 core, Vector2 hand)
    {
        float p = Ease(t, Drift, Catch);
        // Clear the antlers when the viewer stands on the far side of the mask.
        Vector2 arc = facing > 0 ? new(80 * p, -58 - 120 * p * p) : new(0, -58);
        return Vector2.Lerp(core - Vector2.UnitY * (28 * Ease(t, 6, Bloom)), hand, p)
            + arc * MathF.Sin(MathF.PI * p);
    }

    private static void DrawLeaf(SpriteBatch batch, Vector2 core, Vector2 palm)
    {
        float reveal = Ease(age, Bloom - 10, Bloom + 8);
        float fade = 1 - Ease(age, End - 28, End - 12);
        if (fade <= 0)
            return;
        float drift = Ease(age, Drift, Catch);
        float flash = 1 - Ease(Math.Abs(age - Bloom), 0, 16);
        float offer = 1 - Ease(Math.Abs(age - Offer), 0, 17);
        float angle = MathHelper.Lerp(.22f * MathF.Sin(age * .11f), -.78f + facing * .63f, drift);
        float size = (1.37f - .55f * drift + .11f * offer) * reveal * fade;
        // Pin the stem to the animated palm all the way down to the ground and back.
        Vector2 hand = palm + new Vector2(11, -13).RotatedBy(angle) * size - Vector2.UnitY * 2;
        Vector2 at = Flight(age, core, hand);
        if (age > Drift && age < Catch + 12)
        {
            Vector2 next = at;
            for (int k = 1; k <= 12; ++k)
            {
                Vector2 p = Flight(age - k, core, hand);
                float strength = (1 - k / 13f) * (1 - Ease(age, Catch, Catch + 12));
                Thread(batch, next, p, Mint * (.68f * strength));
                if (k % 4 == 0)
                    Star(batch, p + Vector2.UnitY * (k + 7 * MathF.Sin(k + age * .13f)), .1f, Ivory * strength);
                next = p;
            }
        }
        Glow(batch, at, 1.24f + .83f * flash, Mint * (.62f * reveal * fade + .24f * offer));
        Texture2D art = (leaf ??= ModContent.Request<Texture2D>(Art + "EmeraldLeaf")).Value;
        batch.Draw(art, at, null, Color.White * (reveal * fade), angle, art.Size() * .5f, size, SpriteEffects.None, 0);
        if (flash > 0)
            Star(batch, at, .47f, Ivory * flash);
        if (offer > 0)
            Star(batch, at + new Vector2(11, -12).RotatedBy(angle) * size, .24f, Ivory * offer);
    }

    private static void Glow(SpriteBatch batch, Vector2 at, float size, Color tint) =>
        ForestPuppet.Piece(batch, 12, at, 0, new Vector2(size), tint);

    private static void Star(SpriteBatch batch, Vector2 at, float size, Color tint) =>
        ForestPuppet.Piece(batch, 13, at, 0, new Vector2(size), tint);

    private static void Thread(SpriteBatch batch, Vector2 from, Vector2 to, Color tint)
    {
        Vector2 v = to - from;
        if (v.LengthSquared() > .1f)
            batch.Draw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1), tint,
                v.ToRotation(), new Vector2(0, .5f), new Vector2(v.Length() + .5f, 2), SpriteEffects.None, 0);
    }
}
