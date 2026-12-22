using System;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Visuals.ShatteredFirmamentSky;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class MainWorldFirmamentScene : ModSceneEffect
{
    private const string Key = "FracturedRefrain:MainWorldFirmament";
    internal static MainWorldFirmamentSky Sky { get; private set; }

    public override void Load()
    {
        if (Main.netMode != NetmodeID.Server)
            SkyManager.Instance[Key] = Sky = new MainWorldFirmamentSky();
    }

    public override void Unload() => Sky = null;

    public override bool IsSceneEffectActive(Player player) =>
        Main.netMode != NetmodeID.Server && ShatteredFirmamentSystem.FirmamentShattered &&
        ShatteredFirmamentSystem.InMainWorld && player.Center.Y < MainWorldFirmamentSky.SkyLine &&
        SkyManager.Instance[UndyingWyrmsSky.Key]?.IsActive() != true &&
        SkyManager.Instance[FerStarrySky.SkyKey]?.IsActive() != true;

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer || isActive == Sky.Enabled)
            return;
        if (isActive)
            SkyManager.Instance.Activate(Key);
        else
            SkyManager.Instance.Deactivate(Key);
    }
}

internal sealed class MainWorldFirmamentSky : CustomSky
{
    private const string Prefix = "FracturedRefrain/Assets/VFX/vfx_firmament_";
    private readonly Asset<Texture2D> night = ModContent.Request<Texture2D>(Prefix + "night");
    private readonly Asset<Texture2D> veil = ModContent.Request<Texture2D>(Prefix + "veil");
    private readonly Asset<Texture2D> glass = ModContent.Request<Texture2D>(Prefix + "glass");
    private readonly Asset<Texture2D> shards = ModContent.Request<Texture2D>(Prefix + "shards");

    // Bright tips in glass texture pixels, ordered around the breach.
    private static readonly Vector2[] Tips =
    [
        new(682, 491), new(750, 351), new(997, 409), new(1181, 444),
        new(1088, 566), new(1051, 601), new(947, 643), new(802, 582)
    ];

    internal static float SkyLine => Math.Max(160f, (float)Main.worldSurface * 0.35f) * 16;
    internal bool Enabled { get; private set; }
    private float approach;

    public override void Activate(Vector2 position, params object[] args) => Enabled = true;
    public override void Deactivate(params object[] args) => Enabled = false;
    public override void Reset()
    {
        Enabled = false;
        Opacity = approach = 0;
    }
    public override bool IsActive() => Enabled || Opacity > 0;
    public override float GetCloudAlpha() => 1f - Opacity * 0.42f;

    public override void Update(GameTime gameTime)
    {
        if (!ShatteredFirmamentSystem.InMainWorld)
        {
            Reset();
            return;
        }
        float target = 0;
        if (Enabled)
        {
            approach = Utils.GetLerpValue(SkyLine, 52 * 16f, Main.LocalPlayer.Center.Y, true);
            target = MathHelper.SmoothStep(0, 1, approach * 2.4f);
        }
        Opacity += Math.Clamp(target - Opacity, -0.045f, 0.045f);
    }

    public override void Draw(SpriteBatch batch, float minDepth, float maxDepth)
    {
        if (Main.netMode == NetmodeID.Server || minDepth > 2 || maxDepth <= 2 || Opacity <= 0 ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;
        int w = Main.screenWidth, h = Main.screenHeight;
        if (w <= 0 || h <= 0)
            return;
        float time = Main.GlobalTimeWrappedHourly;
        float camera = Main.screenPosition.X;
        batch.Draw(night.Value, new Rectangle(0, 0, w, h), Color.White * (Opacity * (0.68f + 0.32f * approach)));
        Stars(batch, time, camera, Opacity, approach);

        // Zero alpha adds the light of each sheet without changing Terraria's batch state.
        float phase = camera * 0.000014f;
        float crest = 0.19f + 0.15f * approach;
        Color mint = Color.Lerp(new Color(106, 239, 255, 0), new Color(153, 255, 150, 0), approach);
        Color iris = new(175, 101, 255, 0);
        float light = Opacity * (0.35f + 0.65f * approach);
        Curtain(batch, time, phase * 0.6f - time * 0.005f + 0.34f, crest - 0.06f, 0.69f, iris * (light * 0.68f));
        Curtain(batch, time + 4, phase + time * 0.009f, crest, 0.86f, mint * light);
        Curtain(batch, time + 9, phase * 1.4f - time * 0.013f, crest + 0.12f, 0.50f, iris * (light * 0.39f));

        Vector2 focus = new(w * (0.5f + 0.04f * MathF.Sin(phase * 12)), h * (0.16f + approach * 0.22f));
        DrawGlass(batch, focus, 1.04f + approach * 0.34f, Opacity * (0.32f + approach * 0.51f), time);
        Splinters(batch, time, Opacity, approach, camera);
    }

    private void Curtain(SpriteBatch batch, float time, float shift, float crest, float height, Color tint)
    {
        int w = Main.screenWidth, h = Main.screenHeight;
        Texture2D map = veil.Value;
        // Two identical, edge-to-edge sheets keep subpixel movement smooth across the seam.
        float left = -Wrap(shift) * w;
        float span = h * height * (1 + 0.08f * MathF.Sin(time * 0.51f));
        float top = (crest + 0.023f * MathF.Sin(time * 0.39f)) * h - 0.64f * span;
        Vector2 scale = new(w / (float)map.Width, span / map.Height);
        batch.Draw(map, new Vector2(left, top), null, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
        batch.Draw(map, new Vector2(left + w, top), null, tint, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }

    private static float Wrap(float x) => x - MathF.Floor(x);

    private static void Stars(SpriteBatch batch, float time, float camera, float fade, float height)
    {
        int w = Main.screenWidth, h = Main.screenHeight;
        for (int i = 0; i < 96; i++)
        {
            float depth = 1 + i % 3;
            float x = Wrap(i * 0.618034f - camera * depth * 0.012f / w);
            float y = Wrap(i * 0.38271f + height * 0.135f * depth + MathF.Sin(i * 79f));
            float pulse = 0.54f + 0.36f * MathF.Sin(i + time * (1 + 0.27f * depth));
            Color color = new Color(193, 230, 255, 0) * (fade * pulse);
            Vector2 p = new(x * w, y * h);
            Line(batch, p, p + Vector2.UnitY * depth, depth, color);
            if (i % 9 == 0)
            {
                Vector2 arm = Vector2.UnitX * (pulse * 7);
                Line(batch, p - arm, p + arm, 1, color);
                arm = Vector2.UnitY * (pulse * 7);
                Line(batch, p - arm, p + arm, 1, color);
            }
        }
    }

    internal void DrawGlass(SpriteBatch batch, Vector2 focus, float zoom, float fade, float time)
    {
        if (fade <= 0)
            return;
        Texture2D map = glass.Value;
        float scale = zoom * Math.Max(Main.screenWidth / (float)map.Width, Main.screenHeight / (float)map.Height);
        batch.Draw(map, focus, null, Color.White * fade, 0, map.Size() * 0.5f, scale, SpriteEffects.None, 0);

        // A single glint travels along the broken rim.
        if (!ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D flare))
            return;
        float sweep = Wrap(time * 0.11f) * Tips.Length;
        Vector2 offset = Tips[(int)sweep] - map.Size() * 0.5f;
        float pulse = MathF.Sin(MathHelper.Pi * Wrap(sweep));
        batch.Draw(flare, focus + offset * scale, null, new Color(171, 243, 255, 0) * (fade * pulse * pulse),
            time * 0.31f, flare.Size() * 0.5f, scale * (0.21f + 0.36f * pulse), SpriteEffects.None, 0);
    }

    private void Splinters(SpriteBatch batch, float time, float fade, float near, float camera)
    {
        int w = Main.screenWidth, h = Main.screenHeight;
        for (int i = 0; i < 54; i++)
        {
            float depth = Wrap(i * 0.75488f);
            float phase = i * 34.65f + time * (0.15f + depth * 0.16f);
            float u = Wrap(i * 0.618034f - camera * (0.02f + depth * 0.045f) / w + 0.014f * MathF.Cos(phase));
            float v = Wrap(i * 0.41421f + near * 0.28f * (0.58f + depth) + 0.03f * MathF.Sin(phase));
            float edge = MathHelper.SmoothStep(0.12f, 1, 2.2f * Vector2.Distance(new Vector2(u, v), new Vector2(0.5f)));
            float glint = MathF.Pow(MathF.Abs(MathF.Cos(phase)), 16);
            float size = h * (0.012f + 0.073f * depth * depth) * (0.55f + near * 0.45f);
            // Fade before wrapping so a near shard never pops in halfway across an edge.
            float border = Math.Min(Math.Min(u, 1 - u), Math.Min(v, 1 - v));
            float alpha = fade * edge * MathHelper.SmoothStep(0, 1, border * 18);
            DrawShard(batch, i, new Vector2(u * w, v * h), size, phase, alpha * (0.48f + 0.52f * glint));
        }
    }

    internal void DrawShard(SpriteBatch batch, int i, Vector2 p, float size, float phase, float opacity)
    {
        Rectangle cell = new(i % 4 * 128, i / 4 % 4 * 128, 128, 128);
        Vector2 scale = new Vector2(0.14f + 0.86f * MathF.Abs(MathF.Cos(phase)), 1) * (size / 128);
        batch.Draw(shards.Value, p, cell, Color.White * opacity, phase * 0.64f, new Vector2(64), scale, SpriteEffects.None, 0);
    }
}
