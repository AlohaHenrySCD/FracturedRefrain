using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using Terraria.ID;

namespace FracturedRefrain.DrawLayers;

// World-space strokes for the four starter weapons. Sizes are the full soft texture bounds.
internal static class StarterWeaponVfx
{
    internal static float Visibility(Projectile shot) => shot.owner == Main.myPlayer ? 1f : .62f;

    internal static void Stroke(Vector2 from, Vector2 to, float width, Color color)
    {
        Vector2 delta = to - from;
        if (delta.LengthSquared() < 1 || !ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out var beam))
            return;
        Main.EntitySpriteDraw(beam, (from + to) * .5f - Main.screenPosition, null, color,
            delta.ToRotation(), beam.Size() * .5f, new Vector2(delta.Length(), width) / beam.Size(), SpriteEffects.None);
    }

    internal static void Streak(Vector2 tip, float angle, float length, float width, Color color)
    {
        if (length < 1 || !ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var streak))
            return;
        Main.EntitySpriteDraw(streak, tip - Main.screenPosition, null, color, angle,
            streak.Size() * new Vector2(.87f, .5f), new Vector2(length, width) / streak.Size(), SpriteEffects.None);
    }

    internal static void Glint(Vector2 at, float angle, float length, float width, Color color)
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
            return;
        Main.EntitySpriteDraw(star, at - Main.screenPosition, null, color, angle,
            star.Size() * .5f, new Vector2(length, width) / star.Size(), SpriteEffects.None);
    }

    private static ImpactBudget budget;

    internal struct ImpactBudget
    {
        private ulong lastTick;
        private int total, ordinary;

        internal bool TryTake(Camera camera, Vector2 at, ulong tick, bool split)
        {
            if (lastTick != tick)
            {
                lastTick = tick;
                total = ordinary = 0;
            }
            // Keep one of the six slots for a late star-sand split.
            if (total >= 6 || !split && ordinary >= 5)
                return false;

            // Rotated 80 x 28 flares fit inside 48 world pixels, independent of UI scale.
            const float margin = 48f;
            Vector2 offset = at - camera.ScaledPosition;
            Vector2 size = camera.ScaledSize;
            if (offset.X < -margin || offset.Y < -margin || offset.X > size.X + margin || offset.Y > size.Y + margin)
                return false;

            total++;
            if (!split)
                ordinary++;
            return true;
        }
    }

    internal static void Hit(Vector2 at, float angle, Color color, bool split = false)
    {
        // Scaled camera getters can query the graphics device's viewport.
        if (Main.netMode == NetmodeID.Server || Main.dedServ || Main.gameMenu ||
            Main.spriteBatch == null || Main.Camera == null || Main.GameViewMatrix == null)
            return;
        if (!budget.TryTake(Main.Camera, at, Main.GameUpdateCount, split))
            return;
        Main.ParticleSystem_World_BehindPlayers.Add(new Impact(at, angle, color, split));
    }

    // Keep the contact visible even when a pebble and its children all die in the same update.
    private sealed class Impact(Vector2 at, float angle, Color color, bool split) : IParticle
    {
        private int age;
        public bool ShouldBeRemovedFromRenderer => age >= 6;
        public void Update(ref ParticleRendererSettings settings) => age++;

        public void Draw(ref ParticleRendererSettings settings, SpriteBatch spritebatch)
        {
            Vector2 center = at + settings.AnchorPosition;
            float fade = 1 - age / 6f;
            if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
                spritebatch.Draw(star, center, null, color * (.8f * fade), angle + MathHelper.PiOver2,
                    star.Size() * .5f, new Vector2(split ? 80 : 57, 28) * fade / star.Size(), SpriteEffects.None, 0);
            if (!split || !ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var streak))
                return;
            for (int i = -1; i <= 1; i++)
            {
                float ray = angle + i * .85f;
                Vector2 tip = center + ray.ToRotationVector2() * (6 + 19 * (1 - fade * fade));
                spritebatch.Draw(streak, tip, null, color * fade, ray, streak.Size() * new Vector2(.87f, .5f),
                    new Vector2(20, 9) / streak.Size(), SpriteEffects.None, 0);
            }
        }
    }
}
