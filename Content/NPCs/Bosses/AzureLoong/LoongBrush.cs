using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Content.NPCs.Bosses.AzureLoong;

// All positions in world space. No render-state changes and no shared animation history.
internal readonly struct LoongBrush
{
    private readonly SpriteBatch batch;
    private readonly Vector2 screen;
    private readonly Texture2D streak, band, bloom, star;
    private readonly Rectangle strip;

    internal LoongBrush(SpriteBatch batch, Vector2 screen, Texture2D orb)
    {
        this.batch = batch;
        this.screen = screen;
        ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out streak);
        ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out bloom);
        ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out star);
        band = streak ?? orb;
        strip = streak != null ? new Rectangle(210, 19, 22, 26) : new Rectangle(11, 16, 4, 4);
    }

    internal void Stroke(Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 d = b - a;
        batch.Draw(band, a - screen, strip, color, d.ToRotation(), new Vector2(0, strip.Height / 2f),
            new Vector2((d.Length() + 1) / strip.Width, width / strip.Height), SpriteEffects.None, 0);
    }

    internal void Trail(Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 d = b - a;
        if (streak != null && d.LengthSquared() > 1)
            batch.Draw(streak, b - screen, null, color, d.ToRotation(), new Vector2(224, 32),
                new Vector2(d.Length() / 224, width / 64), SpriteEffects.None, 0);
    }

    internal void Light(Vector2 center, float size, Color color, bool flash = false)
    {
        Texture2D texture = flash ? star : bloom;
        if (texture != null)
            batch.Draw(texture, center - screen, null, color, 0, texture.Size() / 2,
                size / texture.Width, SpriteEffects.None, 0);
    }
}
