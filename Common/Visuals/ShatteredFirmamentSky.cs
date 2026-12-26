using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

public sealed class FirmamentScene : ModSceneEffect
{
    private const string Key = "FracturedRefrain:ShatteredFirmament";

    public override void Load()
    {
        if (Main.netMode != NetmodeID.Server)
            SkyManager.Instance[Key] = new ShatteredFirmamentSky();
    }

    public override ModWaterStyle WaterStyle => Main.dedServ || StarSeaPort.FirmamentPort.EndlessSea ? null : ModContent.GetInstance<Content.WaterStyles.StarSeaPort.StarSeaWaterStyle>();
    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override bool IsSceneEffectActive(Player player) =>
        ShatteredFirmamentSystem.FirmamentShattered && ShatteredFirmamentSystem.InFirmament && !StarSeaPort.FirmamentPort.Active;

    public override void SpecialVisuals(Player player, bool isActive)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return;
        SkyManager sky = SkyManager.Instance;
        if (isActive && !sky[Key].IsActive())
            sky.Activate(Key);
        else if (!isActive && sky[Key].IsActive())
            sky.Deactivate(Key);
    }
}

internal sealed class ShatteredFirmamentSky : CustomSky
{
    private static readonly Color Aqua = new(127, 246, 255);
    private static readonly Color Lilac = new(184, 159, 255);
    private bool active;
    public override void Activate(Vector2 position, params object[] args) => active = true;
    public override void Deactivate(params object[] args) => active = false;
    public override void Reset() => active = false;
    public override bool IsActive() => active;
    public override void Update(GameTime gameTime) { }
    public override float GetCloudAlpha() => 0.45f;

    public override void Draw(SpriteBatch batch, float minDepth, float maxDepth)
    {
        if (Main.netMode == NetmodeID.Server || minDepth > 2 || maxDepth <= 2 || !ShatteredFirmamentSystem.InFirmament)
            return;
        float time = Main.GlobalTimeWrappedHourly;
        if (StarSeaPort.FirmamentPort.Active)
            return;
        DrawVault(batch, time, 0.95f, false);
        Vector2 origin = new Vector2(FirmamentTerrain.LandingX * 16, FirmamentTerrain.LandingY * 16) - Main.screenPosition;
        for (int i = -3; i <= 3; i++)
        {
            Vector2 start = origin + Vector2.UnitX * (i * 7 + MathF.Sin(time + i) * 3);
            Line(batch, start, start - Vector2.UnitY * 1760, 14, Aqua * 0.1f);
            Line(batch, start, start - Vector2.UnitY * 1760, 2, Color.White * 0.38f);
        }
    }

    internal static void DrawVault(SpriteBatch batch, float time, float opacity, bool loading)
    {
        int w = Main.screenWidth, h = Main.screenHeight;
        for (int i = 0; i < 48; i++)
        {
            Color color = Color.Lerp(new Color(9, 12, 50), new Color(75, 143, 188), i / 47f);
            int top = i * h / 48;
            int bottom = (i + 1) * h / 48;
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, top, w, bottom - top),
                new Rectangle(0, 0, 1, 1), color * opacity);
        }
        Vector2 focus = new(w * (0.5f + 0.04f * MathF.Sin(time * 0.13f)), h * 0.17f);
        for (int i = -54; i <= 54; i += 3)
        {
            float bend = MathF.Sin(time * 0.51f + i * 0.15f);
            Vector2 start = focus + new Vector2(i * w * 0.009f, h * (0.055f * bend + 0.001f * Math.Abs(i)));
            Vector2 end = start + new Vector2((i - 20) * w * 0.003f, h * (0.4f + 0.18f * bend));
            Color color = Color.Lerp(Aqua, Lilac, 0.5f + 0.5f * bend);
            for (int j = 0; j < 5; j++)
                Line(batch, Vector2.Lerp(start, end, j / 5f), Vector2.Lerp(start, end, (j + 1) / 5f),
                    w * 0.036f, color * ((5 - j) * 0.032f * opacity));
        }
        Cracks(batch, focus, 1f, opacity);
        for (int i = 0; i < 90; i++)
        {
            float pulse = 0.55f + 0.45f * MathF.Sin(i + time * 2f);
            Vector2 star = new((i * 397.31f + 12 * MathF.Sin(time + i) + w) % w,
                h - (i * 133.75f + time * (7 + i % 15)) % h);
            Line(batch, star, star - Vector2.UnitY * (2 + i % 4), 2, Color.White * pulse);
            if (i % 6 == 0)
                Line(batch, star - Vector2.UnitX * 3, star + Vector2.UnitX * 3, 1, Aqua * pulse);
        }
        if (loading)
        {
            for (int i = 0; i < 3; i++)
                for (int x = 0; x < w; x += 24)
                {
                    float wave = MathF.Sin(x * 0.012f + time + i) + 0.5f * MathF.Sin(x * 0.033f - time);
                    int top = (int)(h * (0.72f + i * 0.09f + wave * 0.035f));
                    batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, top, 24, h - top), new Rectangle(0, 0, 1, 1), Aqua * 0.21f);
                }
        }
    }

    internal static void Cracks(SpriteBatch batch, Vector2 focus, float growth, float opacity)
    {
        float span = Math.Max(Main.screenWidth, Main.screenHeight) * 0.075f;
        for (int ray = 0; ray < 13; ray++)
        {
            float angle = ray * MathHelper.TwoPi / 13f + 0.16f * MathF.Sin(ray * 13);
            Vector2 last = focus;
            for (int i = 1; i <= 11 && growth * 11 > i - 1; i++)
            {
                float seed = ray * 52 + i * 23;
                Vector2 next = focus + new Vector2(i, MathF.Sin(seed) * 0.38f).RotatedBy(angle) * span;
                next = Vector2.Lerp(last, next, Math.Min(1, growth * 11 - i + 1));
                float width = 3.5f - i * 0.22f;
                Line(batch, last, next, width * 4, Lilac * (opacity * 0.2f));
                Line(batch, last, next, width + 1, Aqua * opacity);
                Line(batch, last, next, width * 0.6f, Color.White * opacity);
                if (i % 3 == 0)
                {
                    Vector2 fork = last + (next - last).RotatedBy(0.8f) * 0.86f;
                    Line(batch, last, fork, 1.5f, Aqua * opacity);
                    Line(batch, fork, fork + (next - last) * 0.52f, 1, Color.White * opacity);
                }
                last = next;
            }
        }
    }

    internal static void Line(SpriteBatch batch, Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 delta = b - a;
        batch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), color, delta.ToRotation(), new Vector2(0, 0.5f),
            new Vector2(delta.Length(), width), SpriteEffects.None, 0f);
    }
}
