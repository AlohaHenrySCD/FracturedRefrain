using System;
using FracturedRefrain.Content.Projectiles.SkyAi.DeepSeek;
using Microsoft.Xna.Framework;
using Terraria;

namespace FracturedRefrain.Common.Systems.SkyAi.Arcade;

// Defer credit until the projectile leaves the band. A direct hit also crosses the band on approach.
internal sealed class ArcadeGraze
{
    private struct Pass
    {
        internal SkyAiProjectile Shot;
        internal int Identity;
        internal bool Near, Done;
        internal Vector2 Side;
    }

    private readonly Pass[] passes = new Pass[Main.maxProjectiles];
    internal void Reset() => Array.Clear(passes);

    internal void CancelPending()
    {
        foreach (ref Pass pass in passes.AsSpan())
            pass.Near = false;
    }

    internal void Update(SkyAiSession session, Player player, SkyAiArcadeSystem arcade)
    {
        Rectangle body = player.Hitbox, band = body;
        band.Inflate(28, 28);
        for (int i = 0; i < passes.Length; i++)
        {
            Projectile p = Main.projectile[i];
            ref Pass pass = ref passes[i];
            if (pass.Shot != null && (!p.active || p.ModProjectile != pass.Shot || p.identity != pass.Identity))
            {
                // Short-lived beams may close while still beside the player. A disappearing
                // healing drop, however, may have been collected between network updates.
                if (pass.Near && pass.Shot is not DeepSeekDrop)
                    arcade.Graze(pass.Side);
                pass = default;
            }

            if (!p.active || !p.hostile || p.friendly || p.ModProjectile is not SkyAiProjectile shot ||
                shot.EncounterId != session.Id || shot.Kind != session.Kind || shot.BossSlot != session.BossSlot || pass.Done)
                continue;
            pass.Shot = shot;
            pass.Identity = p.identity;
            if (!shot.CanHitPlayer(player) || shot is DeepSeekWave wave && !wave.CanGraze(player.whoAmI))
            {
                pass.Done = pass.Near;
                pass.Near = false;
                continue;
            }

            // Healing projectiles deliberately have CanDamage=false. Lines and lances
            // implement Colliding with their own active windows and line thickness.
            if (!Touches(shot, band))
            {
                if (pass.Near)
                {
                    arcade.Graze(pass.Side);
                    pass.Done = true;
                    pass.Near = false;
                }
                continue;
            }
            if (Touches(shot, body))
            {
                pass.Done = true;
                pass.Near = false;
                continue;
            }
            if (!pass.Near)
            {
                pass.Near = true;
                pass.Side = ContactSide(shot, body, band);
            }
        }
    }

    private static bool Touches(SkyAiProjectile shot, Rectangle box)
    {
        Rectangle hitbox = shot.Projectile.Hitbox;
        return shot is DeepSeekWave wave ? wave.Intersects(box) :
            shot.Colliding(hitbox, box) ?? hitbox.Intersects(box);
    }

    private static Vector2 ContactSide(SkyAiProjectile shot, Rectangle body, Rectangle band)
    {
        // Probe the four strips, since the emitter of a rail or thread can be far off-screen.
        int x = Touches(shot, new Rectangle(band.Left, body.Top, 28, body.Height)) ? -1 :
            Touches(shot, new Rectangle(body.Right, body.Top, 28, body.Height)) ? 1 : 0;
        int y = Touches(shot, new Rectangle(body.Left, band.Top, body.Width, 28)) ? -1 :
            Touches(shot, new Rectangle(body.Left, body.Bottom, body.Width, 28)) ? 1 : 0;
        if (x == 0 && y == 0)
        {
            x = Touches(shot, new Rectangle(band.Left, band.Top, 28, band.Height)) ? -1 : 1;
            y = Touches(shot, new Rectangle(band.Left, band.Top, band.Width, 28)) ? -1 : 1;
        }
        return new Vector2(x * (body.Width / 2 + 6), y * (body.Height / 2 + 6));
    }
}
