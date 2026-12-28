using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode.Engineer;

internal static class EngineerDraw
{
    internal static void Line(Vector2 a, Vector2 b, float width, Color color, bool outline = true)
    {
        if (Main.netMode == NetmodeID.Server || !TextureAssets.MagicPixel.IsLoaded) return;
        Vector2 delta = b - a;
        float length = delta.Length();
        if (length < .01f) return;
        float angle = delta.ToRotation();
        if (outline) Stroke(width + 4, new Color(20, 12, 29) * .86f);
        Stroke(width, color);
        void Stroke(float thickness, Color tint) =>
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1),
                tint, angle, new Vector2(0, .5f), new Vector2(length, thickness), SpriteEffects.None, 0);
    }

    internal static void Rim(Vector2 center, float radius, float aspect, float spin, Color color, int segments)
    {
        Vector2 previous = center + spin.ToRotationVector2() * radius;
        for (int i = 1; i <= segments; ++i)
        {
            float t = MathHelper.TwoPi * i / segments;
            Vector2 next = center + new Vector2(MathF.Cos(t), MathF.Sin(t) * aspect).RotatedBy(spin) * radius;
            if (i % 8 != 0) Line(previous, next, 2, color, false);
            previous = next;
        }
    }
}

public sealed partial class ChiefEngineer
{
    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !TextureAssets.Npc[Type].IsLoaded) return false;
        Vector2 center = NPC.Center - screenPos;
        var texture = TextureAssets.Npc[Type].Value;
        bool icon = NPC.IsABestiaryIconDummy;
        Rectangle frame = texture.Frame(1, Main.npcFrameCount[Type], 0, !icon && exposed > 0 ? 1 : 0);
        if (icon || !Running || frame.Size() != SteamRig.FrameSize)
        {
            // Keep the closed portrait inside its old 69-pixel slot. Resource
            // packs with another layout still get an intact, unsliced body.
            Vector2 pivot = !icon && frame.Size() == SteamRig.FrameSize ? SteamRig.Hub : frame.Size() / 2;
            spriteBatch.Draw(texture, center, frame, Color.White, 0, pivot,
                icon ? 69f / frame.Width : 1f, SpriteEffects.None, 0);
            return false;
        }
        new SteamRig(spriteBatch, texture, frame.Y, center, this).Draw();
        return false;
    }
}
