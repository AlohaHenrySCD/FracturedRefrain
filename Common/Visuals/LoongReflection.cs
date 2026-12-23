using System;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class LoongReflection : ModSystem
{
    private const int Duration = 360;
    private static Vector2 surface;
    private static AzureLoongFate fate;
    private static int remaining;

    internal static void Show(Point shore, AzureLoongFate choice)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        surface = shore.ToWorldCoordinates(8, 16 - Main.tile[shore.X, shore.Y].LiquidAmount / 16);
        fate = choice;
        remaining = Duration;
        string key = choice switch
        {
            AzureLoongFate.Spared => "Borrow",
            AzureLoongFate.Slain => "Map",
            _ => "Stranger",
        };
        Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.LoongStory." + key), Color.Aquamarine);
    }

    public override void ClearWorld() => remaining = 0;

    public override void PostUpdateEverything()
    {
        if (remaining > 0)
            remaining = Main.LocalPlayer.dead || !ShatteredFirmamentSystem.InMainWorld ? 0 : remaining - 1;
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || remaining == 0 || Main.gameMenu || Main.mapFullscreen)
            return;
        int age = Duration - remaining;
        float alpha = MathHelper.SmoothStep(0, 1, age / 36f) * MathHelper.SmoothStep(0, 1, remaining / 75f);
        Vector2 at = surface - Main.screenPosition;
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

        Color light = new Color(146, 233, 255) * alpha;
        for (int i = 0; i < 4; i++)
        {
            float wave = (age + i * 23) % 92 / 92f;
            Vector2 offset = new(66 * wave, 0);
            Vector2 center = at + new Vector2(0, wave * 12);
            Line(center - offset, center + offset, light * (1 - wave));
        }
        if (fate == AzureLoongFate.Slain)
            DrawMap(at - new Vector2(0, 42 + 2 * MathF.Sin(age / 36f)), age, alpha);
        else
        {
            // Reflect the head in narrow strips so the ripple runs through the horns and whiskers.
            Texture2D head = ModContent.Request<Texture2D>("FracturedRefrain/Content/NPCs/Bosses/AzureLoong/AzureLoong").Value;
            float drift = fate == AzureLoongFate.None ? (age - Duration / 2) * 0.29f : 0;
            for (int y = 0; y < head.Height; y += 4)
            {
                float dx = MathF.Sin(age * 0.065f + y * 0.24f) * 2;
                Vector2 top = at + new Vector2(drift + dx - head.Width * 0.36f, y * 0.5f);
                batch.Draw(head, top, new Rectangle(0, head.Height - y - 4, head.Width, 4),
                    new Color(178, 230, 255, 190) * (alpha * (0.84f + dx * 0.06f)),
                    0, Vector2.Zero, new Vector2(0.72f, 0.5f), SpriteEffects.FlipVertically, 0);
            }
        }
        batch.End();
    }

    private static void DrawMap(Vector2 center, int age, float alpha)
    {
        float unfold = MathHelper.SmoothStep(0, 1, age / 56f);
        Color edge = new Color(252, 217, 151) * alpha;
        Color ink = new Color(19, 42, 69) * (0.84f * alpha);
        Vector2 Spot(float x, float y) => center + new Vector2(x * unfold, y);

        for (int i = 0; i < 16; i++)
        {
            int y = i * 4 - 30;
            Vector2 torn = Spot(-62 + i * 7 % 9, y);
            Line(torn, Spot(62, y), ink, 4);
            Line(torn, torn + new Vector2(2, 0), edge, 4);
        }
        Line(Spot(-62, -32), Spot(62, -32), edge);
        Line(Spot(-60, 32), Spot(62, 32), edge);
        Line(Spot(62, -32), Spot(62, 32), edge);
        for (int x = -20; x <= 20; x += 40)
            Line(Spot(x, -32), Spot(x, 32), edge * 0.35f, 1);

        // Two broken ends of the road. The arrow enters from outside and stops short of the gap.
        Line(Spot(-56, 7), Spot(-28, 7), edge);
        Line(Spot(-12, 7), Spot(12, -12), edge);
        Line(Spot(12, -12), Spot(32, -4), edge);
        Line(Spot(32, -4), Spot(48, -20), edge);
        float tip = MathHelper.Lerp(-88, -28, MathHelper.SmoothStep(0, 1, (age - 56) / 72f));
        Color arrow = new Color(155, 253, 255) * (alpha * unfold);
        Line(Spot(-88, 7), Spot(tip, 7), arrow, 3);
        Line(Spot(tip - 9, 0), Spot(tip, 7), arrow, 3);
        Line(Spot(tip - 9, 14), Spot(tip, 7), arrow, 3);
    }

    private static void Line(Vector2 a, Vector2 b, Color color, float width = 2)
    {
        Vector2 delta = b - a;
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, a, new Rectangle(0, 0, 1, 1), color,
            delta.ToRotation(), new Vector2(0, 0.5f), new Vector2(delta.Length(), width), SpriteEffects.None, 0);
    }
}
