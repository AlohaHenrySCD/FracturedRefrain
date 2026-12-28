using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

internal struct ClockworkMotion
{
    internal static readonly Color Gold = new(255, 165, 52, 0);
    internal static readonly Color Cyan = new(48, 219, 255, 0);

    internal static Texture2D Item<T>() where T : ModItem => TextureAssets.Item[ModContent.ItemType<T>()].Value;

    // The 56 × 58 hand points up and right. Pin the centre of its last 2 × 2 pixel to the hit tip.
    internal static void Blade(Vector2 tip, float angle, float scale, Color tint)
    {
        Texture2D blade = Item<Items.Weapons.HourRapier>();
        Main.EntitySpriteDraw(blade, tip - Main.screenPosition, null, tint, angle + MathHelper.PiOver4,
            new Vector2(blade.Width - 1, 1), scale, SpriteEffects.None);
    }

    internal static void Streak(Vector2 tail, Vector2 head, Color tint, float width)
    {
        Vector2 span = head - tail;
        if (span.LengthSquared() < 1 || !ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D texture))
            return;
        Main.EntitySpriteDraw(texture, head - Main.screenPosition, null, tint, span.ToRotation(),
            new Vector2(texture.Width, texture.Height / 2f),
            new Vector2(span.Length() / texture.Width, width / texture.Height), SpriteEffects.None);
    }

    internal static void Glow(Vector2 center, float size, Color tint)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D texture))
            Main.EntitySpriteDraw(texture, center - Main.screenPosition, null, tint, 0,
                texture.Size() / 2, size / texture.Width, SpriteEffects.None);
    }

    internal static void Star(Vector2 point, float angle, float size, Color tint)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D texture))
            Main.EntitySpriteDraw(texture, point - Main.screenPosition, null, tint, angle,
                texture.Size() / 2, size / texture.Width, SpriteEffects.None);
    }

    // Only the most recent contact gets a flash, even in a crowd.
    private ulong until;
    private Vector2 point;
    private Color color;

    internal void RecordHit(NPC target, Vector2 source, Color tint)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        until = Main.GameUpdateCount + 5;
        point = target.Hitbox.ClosestPointInRect(source);
        color = tint;
    }

    internal readonly void DrawHit()
    {
        if (Main.GameUpdateCount >= until)
            return;
        float fade = (until - Main.GameUpdateCount) / 5f;
        Glow(point, 52, color * (.42f * fade));
        Star(point, .85f - fade * .55f, 28 + 34 * fade, new Color(255, 240, 202, 0) * fade);
    }
}
