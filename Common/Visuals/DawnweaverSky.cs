using System;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

// A brief, player-sized sunrise behind the three-thread cut. No world sky, light or filter changes.
[Autoload(Side = ModSide.Client)]
public sealed class DawnweaverSky : ModSystem
{
    private Asset<Texture2D> sky, clouds;

    public override void Load()
    {
        const string path = "FracturedRefrain/Assets/VFX/vfx_vangogh_";
        sky = ModContent.Request<Texture2D>(path + "swirl_full");
        clouds = ModContent.Request<Texture2D>(path + "wind_streams");
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || LucidDreamcoreSkySystem.OwnsSky(Main.LocalPlayer) ||
            !ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
            return;

        SpriteBatch batch = Main.spriteBatch;
        bool drawing = false;
        try
        {
            foreach (Player player in Main.ActivePlayers)
            {
                if (player.dead || (uint)player.heldProj >= Main.maxProjectiles ||
                    player.HeldItem.ModItem is not DawnweaversShears)
                    continue;
                Projectile shot = Main.projectile[player.heldProj];
                if (!shot.active || shot.owner != player.whoAmI || shot.ModProjectile is not DawnweaverHoldout cut ||
                    cut.DawnAge is <= 0 or >= DawnweaverHoldout.CutDuration)
                    continue;

                if (!drawing)
                {
                    batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                        DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
                    drawing = true;
                }
                DrawDawn(batch, bloom, player, cut.DawnAge);
            }
        }
        finally
        {
            if (drawing)
                batch.End();
        }
    }

    private void DrawDawn(SpriteBatch batch, Texture2D bloom, Player player, int age)
    {
        // Use the replicated swing clock, including for a teammate joining halfway through the cut.
        int beat = age - DawnweaverHoldout.CutFrame;
        int after = age - DawnweaverHoldout.ComboFinalFrame;
        const int recovery = DawnweaverHoldout.CutDuration - DawnweaverHoldout.ComboFinalFrame;
        float charge = MathHelper.SmoothStep(0f, 1f, age / (float)DawnweaverHoldout.CutFrame);
        // Four small glimmers travel along the horizon. Only the final hit opens the clouds.
        float pulse = beat >= 0 && after < 0 && beat % DawnweaverHoldout.ComboInterval == 0
            ? .15f + .025f * (beat / DawnweaverHoldout.ComboInterval) : 0f;
        float flash = after < 0 ? pulse : MathHelper.SmoothStep(1f, 0f, after / (recovery - 1f));
        float split = 1f - MathF.Pow(1f - MathHelper.Clamp((after + 1) / 3f, 0f, 1f), 3f);
        float opacity = MathHelper.SmoothStep(0f, 1f, age / 7f) *
            MathHelper.SmoothStep(0f, 1f, (DawnweaverHoldout.CutDuration - 1 - age) / (recovery - 2f)) *
            (player.whoAmI == Main.myPlayer ? 1f : .35f);
        Vector2 center = player.MountedCenter - Main.screenPosition;
        Vector2 drift = Vector2.Clamp(player.velocity, new Vector2(-16), new Vector2(16));
        Vector2 horizon = center - new Vector2(0, 34) - drift * .3f;
        Vector2 origin = bloom.Size() * .5f;

        // Indigo wash behind the sun. The lower half stays translucent around the player's feet.
        float size = .76f + .16f * charge + .08f * split;
        batch.Draw(bloom, horizon, null, new Color(32, 24, 88) * (.65f * opacity), 0f,
            origin, new Vector2(3.1f, 2.25f) * size, SpriteEffects.None, 0f);
        if (ModVfxAssets.TryGet(sky, out Texture2D paint))
        {
            Color tint = Color.Lerp(new Color(128, 132, 255), new Color(255, 141, 133), .5f * (charge + split));
            batch.Draw(paint, center - drift * .6f, null, tint * (.68f * opacity), 0f,
                paint.Size() * .5f, new Vector2(640f, 480f) * size / paint.Size(), SpriteEffects.None, 0f);
        }

        // The first sliver of light stays pinned to the horizon as the disk rises out of the mist.
        float reveal = .23f * charge + .77f * split;
        Vector2 sunCenter = horizon + new Vector2(0f, Math.Min(.5f - reveal, 0f) * 112f);
        Color amber = new(255, 103, 42, 0);
        batch.Draw(bloom, sunCenter, null, amber * ((.44f * charge + .22f * flash) * opacity), 0f,
            origin, new Vector2(1.7f + .84f * split, .56f + split), SpriteEffects.None, 0f);
        if (after >= 0 && ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D ray))
            DrawRays(batch, ray, sunCenter, split, opacity * (.36f + .64f * flash));
        if (ModVfxAssets.TryGet(TextureAssets.Sun, out Texture2D sun))
        {
            int height = Math.Clamp((int)(sun.Height * reveal), 1, sun.Height);
            batch.Draw(sun, horizon, new Rectangle(0, 0, sun.Width, height),
                new Color(255, 224, 154) * (opacity * charge * .94f), 0f,
                new Vector2(sun.Width / 2f, height), 112f / sun.Width, SpriteEffects.None, 0f);
        }

        // Two banks draw together during the windup and part sharply on the same tick as the blade.
        if (ModVfxAssets.TryGet(clouds, out Texture2D cloud))
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 offset = new(side * (106f - 58f * charge + 106f * split), 10f + side * 8f + 20f * split);
                Color tint = Color.Lerp(new Color(137, 147, 255, 0), new Color(255, 151, 72, 0), charge);
                batch.Draw(cloud, horizon + offset + drift * .18f, null, tint * opacity, side * -.09f,
                    cloud.Size() * .5f, new Vector2(402f, 236f) / cloud.Size(),
                    side < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }

        Color gold = new(255, 194, 104, 0);
        batch.Draw(bloom, horizon, null, gold * (opacity * (.42f * charge + .54f * flash)), 0f,
            origin, new Vector2(1f + 1.5f * charge + split, .052f + .13f * flash), SpriteEffects.None, 0f);
        if (flash > 0f && ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float offset = after < 0 ? 32f + 13f * beat : 32f + 196f * split;
                Vector2 spark = horizon + new Vector2(side * offset, 0f);
                batch.Draw(flare, spark, null, new Color(255, 239, 195, 0) * (opacity * flash),
                    0f, flare.Size() * .5f, new Vector2(.7f, .36f), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawRays(SpriteBatch batch, Texture2D ray, Vector2 sun, float split, float opacity)
    {
        // Point the bright end of each tapered brush inward. Leave the center of the disk clear.
        for (int i = -6; i <= 6; i++)
        {
            float angle = MathHelper.PiOver2 + i * .224f + MathF.Sin(i * 3.7f) * .054f;
            Vector2 start = sun - angle.ToRotationVector2() * (24f + 26f * split);
            float reach = (88f + 12f * Math.Abs(i) + 24f * MathF.Cos(i * 2.4f)) * (.48f + .52f * split);
            float width = i % 3 == 0 ? 62f : 24f;
            batch.Draw(ray, start, null, new Color(255, 157, 74, 0) * (.32f * opacity), angle,
                new Vector2(ray.Width * .9f, ray.Height * .5f), new Vector2(reach, width) / ray.Size(),
                SpriteEffects.None, 0f);
        }
    }
}
