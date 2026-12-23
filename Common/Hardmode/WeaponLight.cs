using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode;

// World-space accents drawn into the active premultiplied sprite batch. All
// sizes are in pixels, independent of the resolution of the workshop textures.
internal static class WeaponLight
{
    internal static void Glow(Vector2 center, float diameter, Color color, float strength) =>
        Draw(ModVfxAssets.BloomCircle, center, new Vector2(diameter), color, strength, 0);

    internal static void Star(Vector2 center, float diameter, Color color, float strength, float rotation = 0) =>
        Draw(ModVfxAssets.StarFlare4Pt, center, new Vector2(diameter), color, strength, rotation);

    internal static void Ring(Vector2 center, float diameter, Color color, float strength, float squash = 1, float rotation = 0) =>
        Draw(ModVfxAssets.ShockwaveRing, center, new Vector2(diameter, diameter * squash), color, strength, rotation);

    internal static void Beam(Vector2 from, Vector2 to, float width, Color color, float strength) =>
        Span(ModVfxAssets.EnergyBeam, from, to, width, color, strength);

    internal static void Streak(Vector2 tail, Vector2 head, float width, Color color, float strength) =>
        Span(ModVfxAssets.MeteorStreak, tail, head, width, color, strength);

    private static void Span(Asset<Texture2D> asset, Vector2 a, Vector2 b, float width, Color color, float strength)
    {
        Vector2 delta = b - a;
        if (delta.LengthSquared() < .25f) return;
        Draw(asset, (a + b) * .5f, new Vector2(delta.Length(), width), color, strength, delta.ToRotation());
    }

    private static void Draw(Asset<Texture2D> asset, Vector2 center, Vector2 size, Color color, float strength, float rotation)
    {
        if (Main.netMode == NetmodeID.Server || strength <= .005f || size.X <= 0 || size.Y <= 0 ||
            !ModVfxAssets.TryGet(asset, out Texture2D texture)) return;
        Vector2 screen = center - Main.screenPosition;
        float margin = Math.Max(size.X, size.Y) * .75f;
        if (screen.X < -margin || screen.Y < -margin ||
            screen.X > Main.screenWidth + margin || screen.Y > Main.screenHeight + margin) return;
        color.A = 0;
        Main.EntitySpriteDraw(texture, screen, null, color * Math.Min(1f, strength), rotation,
            texture.Size() * .5f, size / texture.Size(), SpriteEffects.None);
    }
}
