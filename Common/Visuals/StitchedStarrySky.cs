using System;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

// A fragment of sky behind the wearer. Never activate the full-screen Fer sky or its filter.
[Autoload(Side = ModSide.Client)]
public sealed class StitchedStarrySky : ModSystem
{
    private Asset<Texture2D> sky, brush, wind, moon, star;

    public override void Load()
    {
        static Asset<Texture2D> Layer(string name) =>
            ModContent.Request<Texture2D>("FracturedRefrain/Assets/VFX/vfx_vangogh_" + name);
        sky = Layer("swirl_full");
        brush = Layer("swirl_ring");
        wind = Layer("wind_streams");
        moon = Layer("moon");
        star = Layer("star_gold");
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu ||
            !sky.IsLoaded || !brush.IsLoaded || !wind.IsLoaded || !moon.IsLoaded || !star.IsLoaded)
            return;

        // All three companions carry the same timer. Draw once, even during staggered sync.
        Span<int> remaining = stackalloc int[Main.maxPlayers];
        remaining.Clear();
        bool visible = false;
        foreach (Projectile shot in Main.ActiveProjectiles)
        {
            if (shot.ModProjectile is not StitchedKalton { EncoreTicks: > 0 } kalton ||
                (uint)shot.owner >= Main.maxPlayers)
                continue;
            Player player = Main.player[shot.owner];
            if (!player.active || player.dead || player.HeldItem.ModItem is not StitchedStarlightValise)
                continue;
            remaining[shot.owner] = Math.Max(remaining[shot.owner], kalton.EncoreTicks);
            visible = true;
        }
        if (!visible)
            return;

        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            for (int i = 0; i < remaining.Length; i++)
                if (remaining[i] > 0)
                    DrawSky(batch, Main.player[i], remaining[i]);
        }
        finally
        {
            batch.End();
        }
    }

    private void DrawSky(SpriteBatch batch, Player player, int ticks)
    {
        float age = 300 - ticks;
        float open = MathHelper.SmoothStep(0, 1, age / 21f);
        float fade = MathHelper.SmoothStep(0, 1, ticks / 30f);
        float size = open * fade;
        float alpha = size * (player.whoAmI == Main.myPlayer ? 1f : .35f);
        float t = age / 60f;
        Vector2 hand = player.MountedCenter + new Vector2(player.direction * 16f, -4f);
        Vector2 center = Vector2.Lerp(hand, player.Center - new Vector2(0, 48), size) - Main.screenPosition;
        Vector2 drift = Vector2.Clamp(player.velocity, new Vector2(-14), new Vector2(14));
        Vector2 span = new(560, 416);

        void Paint(Texture2D layer, Vector2 offset, Vector2 extent, float rotation, float strength)
        {
            Vector2 dims = layer.Size();
            batch.Draw(layer, center + offset * size, null, Color.White * (strength * alpha),
                rotation, dims * .5f, extent * size / dims, SpriteEffects.None, 0);
        }

        // The thin wash stays transparent at the player. Denser broken brushwork lives on the rim.
        Paint(sky.Value, -drift * .65f, span, .035f * MathF.Sin(t), .24f);
        Paint(brush.Value, new Vector2(5 * MathF.Sin(t), -6) - drift * .35f,
            span, -.075f + .055f * t, .54f);
        Paint(wind.Value, new Vector2(12 * MathF.Sin(1.6f * t), -14), span,
            .11f * MathF.Cos(t * .8f), .70f);
        Paint(moon.Value, new Vector2(118, -81 - 4 * t) - drift * .55f, new Vector2(110),
            -.14f, .96f);

        // Three lights drift independently, then wink out in sequence before the sky closes.
        for (int i = 0; i < 3; i++)
        {
            float phase = 2.1f * i + 2.6f * t;
            float pulse = .85f + .15f * MathF.Sin(phase);
            Vector2 point = i switch { 0 => new(-152, -23), 1 => new(-51, -114), _ => new(170, 40) };
            point += new Vector2(6 * MathF.Cos(phase * .4f), 5 * MathF.Sin(phase * .6f));
            float light = MathHelper.SmoothStep(0, 1, (ticks - 8 * i) / 14f);
            Paint(star.Value, point, new Vector2(66 * pulse), phase * .06f, pulse * light);
        }
    }
}
