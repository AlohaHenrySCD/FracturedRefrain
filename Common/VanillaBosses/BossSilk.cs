using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Renderers;

namespace FracturedRefrain.Common.VanillaBosses;

internal static class BossSilk
{
    internal static bool Ready => ModVfxAssets.MeteorStreak is { IsLoaded: true } &&
        ModVfxAssets.BloomCircle is { IsLoaded: true } && ModVfxAssets.StarFlare4Pt is { IsLoaded: true };

    // The 256x64 meteor peaks at x=224. Its bright head is 20 texels wide across
    // the axis. Keep soft shoulders, but never carry the head past the endpoint.
    internal static void Streak(Vector2 from, Vector2 to, float width, Color color) =>
        Span(from, to, width, color, new Rectangle(0, 12, 224, 40));

    // Use only the plateau for danger lines. Even the first and last pixels must
    // remain visible while the brighter moving streak passes over them.
    internal static void Beam(Vector2 from, Vector2 to, float width, Color color) =>
        Span(from, to, width, color, new Rectangle(216, 18, 12, 28));

    private static void Span(Vector2 from, Vector2 to, float width, Color color, Rectangle crop)
    {
        Vector2 delta = to - from;
        if (delta.LengthSquared() < .01f || width <= 0)
            return;
        Main.EntitySpriteDraw(ModVfxAssets.MeteorStreak.Value, from - Main.screenPosition,
            crop, color, delta.ToRotation(), new Vector2(0, crop.Height * .5f),
            new Vector2(delta.Length() / crop.Width, width / 20f), SpriteEffects.None);
    }

    internal static void Bloom(Vector2 center, float diameter, Color color) =>
        Light(ModVfxAssets.BloomCircle.Value, center, diameter, color, 0);

    internal static void Star(Vector2 center, float diameter, Color color, float rotation = 0f) =>
        Light(ModVfxAssets.StarFlare4Pt.Value, center, diameter, color, rotation);

    private static void Light(Texture2D texture, Vector2 center, float diameter, Color color, float rotation) =>
        Main.EntitySpriteDraw(texture, center - Main.screenPosition, null, color, rotation,
            texture.Size() * .5f, diameter / texture.Width, SpriteEffects.None);

    internal static void Impact(BossShot shot, Vector2 center, Color tint)
    {
        if (!Ready || shot is not (WallShot or SegmentLaser or ProbeSweep or PetalShot or ThornBall or
            SpiralSpore or TempleColumn or TempleSweep or TempleQuake or FrostSplit or HuntingFlame or CrossArc or StarCross))
            return;
        if (shot is SegmentLaser or ProbeSweep)
            tint = EarlyBossArt.Arc;
        tint.A = 0;
        Main.ParticleSystem_World_OverPlayers.Add(new HitSpark(center, tint));
    }

    // Independent of the attack lifetime, including a hit on the final beam tick.
    private sealed class HitSpark(Vector2 center, Color tint) : IParticle
    {
        private int age;
        public bool ShouldBeRemovedFromRenderer => age >= 8;
        public void Update(ref ParticleRendererSettings settings) => age++;
        public void Draw(ref ParticleRendererSettings settings, SpriteBatch batch)
        {
            if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var texture))
                return;
            float fade = 1 - age / 8f;
            batch.Draw(texture, center + settings.AnchorPosition, null, tint * (.85f * fade),
                .65f - fade, texture.Size() * .5f, 72 * fade / texture.Width, SpriteEffects.None, 0);
        }
    }
}
