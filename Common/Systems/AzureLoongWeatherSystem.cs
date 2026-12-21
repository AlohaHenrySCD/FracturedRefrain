using System;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class AzureLoongWeatherSystem : ModSystem
{
    private const int LingerDuration = 900; // 15 seconds after the fight ends
    private const int FadeWindow = 240;
    private bool stormActive;
    private int lingerTicks;
    private int syncCooldown;
    private int bellTicks;

    internal void CallStorm()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        bellTicks = 60 * 60;
        syncCooldown = 0;
    }

    public override void ClearWorld()
    {
        stormActive = false;
        bellTicks = 0;
        lingerTicks = 0;
        syncCooldown = 0;
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        bool stormBossAlive = false;
        int loongType = ModContent.NPCType<AzureLoong>();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.type == loongType && npc.ModNPC is AzureLoong loong && loong.StormPhase)
            {
                stormBossAlive = true;
                break;
            }
        }
        bool bellActive = bellTicks > 0;
        if (bellActive)
            bellTicks--;
        if (stormBossAlive || bellActive)
        {
            bool justStarted = !stormActive;
            stormActive = true;
            lingerTicks = LingerDuration;

            if (!Main.raining)
                Main.StartRain();
            Main.rainTime = Math.Max(Main.rainTime, LingerDuration + 300);
            Main.maxRaining = MathHelper.Lerp(Main.maxRaining, 0.85f, 0.08f);
            Main.cloudAlpha = MathHelper.Lerp(Main.cloudAlpha, 0.85f, 0.06f);
            if (MathF.Abs(Main.windSpeedTarget) < 0.65f)
                Main.windSpeedTarget = Main.windSpeedTarget < 0f ? -0.72f : 0.72f;
            Main.windSpeedCurrent = MathHelper.Lerp(Main.windSpeedCurrent, Main.windSpeedTarget, 0.05f);

            if (justStarted || --syncCooldown <= 0)
            {
                syncCooldown = 60;
                SyncWeather();
            }
            return;
        }

        if (!stormActive)
            return;

        lingerTicks--;
        if (lingerTicks > 0)
        {
            if (lingerTicks <= FadeWindow)
            {
                float keep = lingerTicks / (float)FadeWindow;
                Main.maxRaining = MathF.Min(Main.maxRaining, MathHelper.Lerp(0.15f, 0.85f, keep));
                Main.cloudAlpha = MathF.Min(Main.cloudAlpha, MathHelper.Lerp(0.1f, 0.85f, keep));
                Main.windSpeedTarget = MathHelper.Lerp(0.15f, Main.windSpeedTarget, 0.96f);
            }
            if (--syncCooldown <= 0)
            {
                syncCooldown = 60;
                SyncWeather();
            }
            return;
        }

        stormActive = false;
        Main.StopRain();
        Main.windSpeedTarget = Math.Clamp(Main.windSpeedTarget, -0.2f, 0.2f);
        SyncWeather();
    }

    private static void SyncWeather()
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }
}
