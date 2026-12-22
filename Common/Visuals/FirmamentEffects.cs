using System;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.Orbit;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Visuals;

public sealed class FirmamentEffects : ModSystem
{
    private const int Duration = 132;
    private static int remaining;

    public override void ClearWorld() => remaining = 0;

    internal static void Play()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        remaining = Duration;
        SoundEngine.PlaySound(SoundID.Shatter);
        SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.5f, Volume = 0.85f });
        for (int i = 0; i < 95; i++)
        {
            Vector2 velocity = Main.rand.NextVector2CircularEdge(12, 16) * Main.rand.NextFloat(0.25f, 1f);
            Dust dust = Dust.NewDustPerfect(Main.LocalPlayer.Center + velocity * 7, DustID.BlueCrystalShard, velocity);
            dust.noGravity = true;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.Server && remaining > 0 && --remaining == Duration - 18)
            SoundEngine.PlaySound(SoundID.Shatter with { Pitch = -0.7f, Volume = 0.5f });
    }

    public override void ModifyScreenPosition()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        // Bias the view upward on approach, keeping the player visible even when zoomed in.
        Player player = Main.LocalPlayer;
        if (ShatteredFirmamentSystem.InFirmament && !player.dead && player.Center.Y < SkySatellite.EngagementY
            && NPC.AnyNPCs(ModContent.NPCType<SkySatellite>()))
        {
            float height = Main.screenHeight / Main.GameViewMatrix.Zoom.Y;
            float lift = MathHelper.SmoothStep(0, height * 0.36f,
                (SkySatellite.EngagementY - player.Center.Y) / (72 * 16f));
            Main.screenPosition.Y -= lift;
        }

        if (remaining > Duration - 32)
            Main.screenPosition += Main.rand.NextVector2Circular(8, 8) * ((remaining - Duration + 32) / 32f);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode != NetmodeID.Server && remaining > 0)
            layers.Insert(0, new LegacyGameInterfaceLayer("FracturedRefrain: Firmament", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        int age = Duration - remaining;
        float opacity = Math.Min(1f, remaining / 65f);
        Vector2 focus = new(Main.screenWidth / 2f, Main.screenHeight * 0.34f);
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Rectangle(0, 0, 1, 1),
            new Color(19, 12, 53) * (0.48f * opacity));
        if (ShatteredFirmamentSystem.InMainWorld)
            DrawMainWorldBurst(focus, age, opacity);
        else
            DrawSubworldBurst(focus, age, opacity);
        if (age < 16)
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), new Rectangle(0, 0, 1, 1),
                Color.White * (0.85f - age * 0.05f));
        return true;
    }

    private static void DrawMainWorldBurst(Vector2 focus, int age, float opacity)
    {
        // The first impact exposes the panes. The second hit knocks the rim past the camera.
        float release = MathHelper.SmoothStep(0, 1, (age - 18) / 72f);
        MainWorldFirmamentScene.Sky.DrawGlass(Main.spriteBatch, focus, 1.34f + 2.8f * release, opacity * (1 - release), age / 60f);
        for (int i = 0; i < 84; i++)
        {
            float t = Math.Max(0, age - i % 19) / 60f;
            Vector2 direction = (i * 2.4f).ToRotationVector2();
            Vector2 p = focus + Main.screenHeight * (direction * (0.035f + t * (0.24f + i % 17 * 0.067f))
                + Vector2.UnitY * (0.34f * t * t));
            float size = Main.screenHeight * (0.012f + i % 9 * 0.009f) * (1 + t);
            MainWorldFirmamentScene.Sky.DrawShard(Main.spriteBatch, i, p, size, i + t * (2 + i % 7),
                opacity * Math.Min(1, t * 12));
        }
    }

    private static void DrawSubworldBurst(Vector2 focus, int age, float opacity)
    {
        ShatteredFirmamentSky.Cracks(Main.spriteBatch, focus, Math.Min(1, age / 13f), opacity);
        for (int i = 0; i < 110; i++)
        {
            Vector2 direction = (i * 2.4f).ToRotationVector2();
            Vector2 p = focus + direction * ((age + 1) * (3 + i % 16)) + Vector2.UnitY * age * age * 0.03f;
            Vector2 edge = direction.RotatedBy(age * 0.06f) * (8 + i % 21);
            ShatteredFirmamentSky.Line(Main.spriteBatch, p, p + edge, 3 + i % 4, Color.Cyan * (0.64f * opacity));
            ShatteredFirmamentSky.Line(Main.spriteBatch, p, p + edge * 0.73f, 2, Color.White * opacity);
        }
    }
}
