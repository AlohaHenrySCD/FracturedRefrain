using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Renderers;
using Terraria.ID;

namespace FracturedRefrain.Common.Hardmode;

// A single renderer entry owns the whole small burst, including the decaying
// glint after the killing projectile has already left the world.
internal sealed class WeaponImpact(Vector2 position, float bearing, Color tint,
    bool critical, bool ripple) : IParticle
{
    private static ulong lastTick;
    private static int emitted;
    private int age;
    public bool ShouldBeRemovedFromRenderer => age >= 12;
    public void Update(ref ParticleRendererSettings settings) => age++;

    internal static void Emit(Vector2 position, Vector2 velocity, Color tint, bool critical, bool ripple)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu) return;
        Vector2 screen = position - Main.screenPosition;
        if (screen.X < -64 || screen.Y < -64 ||
            screen.X > Main.screenWidth + 64 || screen.Y > Main.screenHeight + 64) return;
        if (lastTick != Main.GameUpdateCount)
        {
            lastTick = Main.GameUpdateCount;
            emitted = 0;
        }
        // Bound simultaneous feedback from piercing volleys and clustered targets.
        if (emitted >= 5) return;
        float angle = velocity.LengthSquared() > .01f ? velocity.ToRotation() : emitted * 2.4f;
        emitted++;
        Main.ParticleSystem_World_OverPlayers.Add(new WeaponImpact(position, angle, tint, critical, ripple));
    }

    public void Draw(ref ParticleRendererSettings settings, SpriteBatch spritebatch)
    {
        Vector2 at = position + settings.AnchorPosition;
        float t = age / 12f, fade = 1 - t;
        float reach = critical ? 60 : 38;
        Color glow = Color.Lerp(tint, Color.White, .3f);
        glow.A = 0;
        if (ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out var star))
            spritebatch.Draw(star, at, null, glow * (.9f * fade * fade), bearing + .6f * t,
                star.Size() * .5f, (reach * 2.4f * fade) / star.Width, SpriteEffects.None, 0);
        Color accent = tint;
        accent.A = 0;
        if (ripple && ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out var wave))
            spritebatch.Draw(wave, at, null, accent * (.58f * fade), bearing,
                wave.Size() * .5f, new Vector2(.68f, 1f) * ((1.9f - 1.5f * fade * fade) * reach / wave.Width),
                SpriteEffects.None, 0);
        if (!ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var streak)) return;
        int rays = critical ? 6 : 4;
        for (int i = 0; i < rays; i++)
        {
            float angle = bearing + i * 2.4f + .3f;
            float dist = reach * (1 - fade * fade) * (.54f + i % 3 * .23f);
            Vector2 center = at + angle.ToRotationVector2() * dist + Vector2.UnitY * (9 * t * t);
            spritebatch.Draw(streak, center, null, (i % 2 == 0 ? glow : accent) * (.85f * fade),
                angle, streak.Size() * .5f, new Vector2(19 * fade + 2, 6) / streak.Size(), SpriteEffects.None, 0);
        }
    }
}
