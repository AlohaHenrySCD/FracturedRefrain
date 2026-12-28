using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;

// Frame-local. The NPC and the hazard both have the same pocket watch as their base texture.
internal readonly struct RabbitWatchBrush
{
    private readonly SpriteBatch batch;
    private readonly Texture2D streak, star, band;
    private readonly Rectangle crop;

    internal RabbitWatchBrush(SpriteBatch batch, Texture2D watch)
    {
        this.batch = batch;
        ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out streak);
        ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out star);
        // Cut the bright head across its soft shoulders, so the entire tinted band
        // fits inside the collision width. Fall back to the watch's ivory face.
        band = streak ?? watch;
        crop = streak != null ? new Rectangle(210, 19, 22, 26) : new Rectangle(10, 18, 6, 4);
    }

    internal void Band(Vector2 from, float angle, float length, float width, Color color) =>
        batch.Draw(band, from, crop, color, angle, new Vector2(0, crop.Height * 0.5f),
            new Vector2(length / crop.Width, width / crop.Height), SpriteEffects.None, 0);

    internal void Trail(Vector2 from, Vector2 to, float height, Color glow)
    {
        if (streak == null)
            return;
        Vector2 delta = to - from;
        if (delta.LengthSquared() < 1)
            return;
        // Stop at the bright head, without extending the halo past the needle tip.
        batch.Draw(streak, from, new Rectangle(0, 0, 224, 64), glow, delta.ToRotation(),
            new Vector2(0, 32), new Vector2(delta.Length() / 224, height / 64), SpriteEffects.None, 0);
    }

    internal void Flash(Vector2 center, float angle, float size, Color glow)
    {
        if (star != null)
            batch.Draw(star, center, null, glow, angle, star.Size() * 0.5f,
                size / star.Width, SpriteEffects.None, 0);
    }
}
