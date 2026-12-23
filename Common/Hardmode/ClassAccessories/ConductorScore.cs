using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ClassAccessories;

// A personal range indicator; notes are sprites, never damaging projectiles.
[Autoload(Side = ModSide.Client)]
public sealed class ConductorScore : ModSystem
{
    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !Main.LocalPlayer.active)
            return;
        var player = Main.LocalPlayer;
        var bell = player.GetModPlayer<ConductorPlayer>();
        if (bell.Remaining <= 0 || player.dead || player.ghost)
            return;
        Main.instance.LoadProjectile(ProjectileID.EighthNote);
        Texture2D music = TextureAssets.Projectile[ProjectileID.EighthNote].Value;
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            float fade = Math.Min(1f, bell.Remaining / 18f);
            float beat = Main.GlobalTimeWrappedHourly * .65f;
            WeaponLight.Ring(bell.Center, ConductorPlayer.Radius * 2, Color.Goldenrod, .35f * fade);
            for (int i = 0; i < 8; i++)
            {
                Vector2 offset = (beat + MathHelper.TwoPi * i / 8).ToRotationVector2() * ConductorPlayer.Radius;
                Note(bell.Center + offset, .65f * fade);
            }
            if (bell.Cue > 0)
            {
                foreach (Projectile shot in Main.ActiveProjectiles)
                    if (shot.owner == player.whoAmI && (shot.minion || shot.sentry))
                        Note(shot.Top - new Vector2(0, 36 - bell.Cue), bell.Cue / 30f);
            }
            if (bell.Accent > 0)
                Note(bell.AccentPosition - new Vector2(0, 42 - bell.Accent * 1.5f), bell.Accent / 20f);
        }
        finally
        {
            batch.End();
        }

        void Note(Vector2 position, float strength)
        {
            WeaponLight.Glow(position, 34, Color.Gold, strength * .6f);
            batch.Draw(music, position - Main.screenPosition, null, Color.Gold * strength, -.12f,
                music.Size() * .5f, 16f / music.Height, SpriteEffects.None, 0);
        }
    }
}
