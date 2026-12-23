using System;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

// A local window into Fer's sky. Never activate the full-screen sky, filter or tile tint.
[Autoload(Side = ModSide.Client)]
public sealed class StitchedStarrySky : ModSystem
{
    private const int Width = 640, Height = 480;
    private Texture2D dome, wind;

    public override void PostSetupContent()
    {
        // ModVfxAssets owns the original sky. Prepare two private cutouts once on the graphics thread.
        ModVfxAssets.SkyVanGoghBase.Wait?.Invoke();
        ModVfxAssets.SkyVanGoghWind.Wait?.Invoke();
        Main.QueueMainThreadAction(BuildLayers);
    }

    private void BuildLayers()
    {
        if (!ModVfxAssets.TryGet(ModVfxAssets.SkyVanGoghBase, out Texture2D sky) ||
            !ModVfxAssets.TryGet(ModVfxAssets.SkyVanGoghWind, out Texture2D sea))
            return;

        // The moon is in the right half of the 2560 x 1120 painting. Take a single continuous
        // 4:3 window from each panorama so the moving cloud layer never needs a wrap seam.
        Color[] pixels = new Color[4 * Width * Height];
        dome = Feather(sky, sky.Width - Width * 2, pixels);
        wind = Feather(sea, (sea.Width - Width * 2) / 2, pixels);
    }

    private static Texture2D Feather(Texture2D source, int left, Color[] pixels)
    {
        const int stride = Width * 2;
        source.GetData(0, new Rectangle(left, 0, stride, Height * 2), pixels, 0, pixels.Length);
        // Downsample 2x2 in place. Fade premultiplied RGB along with alpha to avoid a bright fringe
        // on the additive wind, keeping the owner's immediate surroundings more transparent.
        for (int y = 0; y < Height; y++)
        {
            float v = 2f * y / (Height - 1) - 1f;
            for (int x = 0; x < Width; x++)
            {
                float u = 2f * x / (Width - 1) - 1f;
                float radius = MathF.Sqrt(u * u + v * v);
                float alpha = MathHelper.SmoothStep(1f, 0f, (radius - .58f) / .42f) *
                    MathHelper.SmoothStep(.38f, 1f, radius / .46f);
                int i = 2 * (y * stride + x);
                Vector4 sum = pixels[i].ToVector4() + pixels[i + 1].ToVector4() +
                    pixels[i + stride].ToVector4() + pixels[i + stride + 1].ToVector4();
                pixels[y * Width + x] = new Color(sum * (.25f * alpha));
            }
        }
        Texture2D layer = new(source.GraphicsDevice, Width, Height);
        layer.SetData(pixels, 0, Width * Height);
        return layer;
    }

    public override void Unload()
    {
        // Queue after any pending BuildLayers, even on a reload before the first world draw.
        Main.QueueMainThreadAction(() =>
        {
            dome?.Dispose();
            wind?.Dispose();
            dome = wind = null;
        });
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || dome == null || wind == null ||
            LucidDreamcoreSkySystem.HasSkyPriority)
            return;

        Span<int> remaining = stackalloc int[Main.maxPlayers];
        remaining.Clear();
        bool visible = false;
        foreach (Projectile shot in Main.ActiveProjectiles)
        {
            if (shot.ModProjectile is not StitchedStarryDomain || (uint)shot.owner >= Main.maxPlayers)
                continue;
            Player player = Main.player[shot.owner];
            if (!player.active || player.dead)
                continue;
            remaining[shot.owner] = Math.Max(remaining[shot.owner], shot.timeLeft);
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
        float age = StitchedStarryDomain.DurationTicks - ticks;
        float open = MathHelper.SmoothStep(0, 1, age / 20f);
        float fade = MathHelper.SmoothStep(0, 1, ticks / 25f);
        float alpha = open * fade * (player.whoAmI == Main.myPlayer ? 1f : .35f);
        float size = MathHelper.Lerp(.75f, 1f, open);
        Vector2 center = player.Center - Main.screenPosition;
        Vector2 origin = new(Width / 2, Height / 2);
        Vector2 drift = Vector2.Clamp(player.velocity, new Vector2(-14), new Vector2(14));
        Vector2 skyOffset = new Vector2(6 * MathF.Sin(age * .012f), 0) - drift * .46f;
        Vector2 windOffset = new Vector2(24 - age * .16f, 4 * MathF.Cos(age * .02f)) - drift * .22f;
        batch.Draw(dome, center + skyOffset, null, Color.White * (.76f * alpha),
            0f, origin, size, SpriteEffects.None, 0f);
        batch.Draw(wind, center + windOffset, null, new Color(255, 255, 255, 0) * (.84f * alpha),
            0f, origin, size, SpriteEffects.None, 0f);

        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            return;
        // Fer's gold, cyan and ivory lights, kept well inside the feathered rim.
        for (int i = 0; i < 12; i++)
        {
            float phase = i * 2.4f;
            float speed = .025f + i % 3 * .006f;
            float pulse = .5f + .5f * MathF.Sin(phase + age * speed);
            float depth = .45f + i % 5 * .08f;
            Vector2 point = (phase + age * .0006f).ToRotationVector2() * origin * depth;
            point += new Vector2(6 * MathF.Sin(phase + age * .018f), 0) - drift * depth;
            Color tint = (i % 3) switch
            {
                0 => new Color(255, 224, 140, 0),
                1 => new Color(132, 214, 255, 0),
                _ => new Color(245, 248, 255, 0)
            };
            batch.Draw(flare, center + point * size, null, tint * (alpha * (.26f + .6f * pulse * pulse)),
                phase + age * .0022f, flare.Size() * .5f, (.1f + pulse * .07f) * size, SpriteEffects.None, 0f);
        }
    }
}
