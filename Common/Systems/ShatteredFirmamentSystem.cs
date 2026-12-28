using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.NPCs.Bosses.Orbit;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Net.Sockets;

namespace FracturedRefrain.Common.Systems;

// Only the optional implementation mentions types provided by SubworldLibrary.
internal interface IFirmamentTravel
{
    bool InMainWorld { get; }
    bool InFirmament { get; }
    void Enter(int player);
    void Exit();
}

public sealed class ShatteredFirmamentSystem : ModSystem
{
    internal const string TextKey = "Mods.FracturedRefrain.Common.Firmament.";
    private const string ShatteredKey = "ShatteredFirmament";
    private const string GeneratedKey = "MainWorldRemnantsGenerated";
    private const float Ceiling = 760f;
    private static readonly Color Glow = new(148, 240, 255);
    private static readonly ISocket[] Departures = new ISocket[Main.maxPlayers];
    private static readonly bool[] LeftMainServer = new bool[Main.maxPlayers];
    internal static int TerrainVersion { get; private set; }
    private static int riftX;
    private static bool prompted;

    public static bool FirmamentShattered { get; internal set; }
    public static bool MainWorldRemnantsGenerated { get; private set; }
    public static bool DownedSkySatellite { get; private set; }
    internal static IFirmamentTravel Travel { get; set; }
    internal static bool InMainWorld => Travel?.InMainWorld != false;
    internal static bool InFirmament => Travel?.InFirmament == true;
    internal static bool Returning { get; set; }

    public override void ClearWorld()
    {
        FirmamentShattered = MainWorldRemnantsGenerated = DownedSkySatellite = prompted = Returning = false;
        TerrainVersion = 0;
        riftX = 0;
        Array.Clear(Departures);
        Array.Clear(LeftMainServer);
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // During single-player travel Current already points to the destination when the source is saved.
        if (TerrainVersion > 0)
            tag[nameof(TerrainVersion)] = TerrainVersion;
        tag[ShatteredKey] = FirmamentShattered;
        tag[GeneratedKey] = MainWorldRemnantsGenerated;
        if (DownedSkySatellite)
            tag[nameof(DownedSkySatellite)] = true;
        tag["FirmamentRiftX"] = riftX;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        TerrainVersion = InFirmament ? tag.GetInt(nameof(TerrainVersion)) : 0;
        FirmamentShattered = tag.GetBool(ShatteredKey);
        MainWorldRemnantsGenerated = tag.GetBool(GeneratedKey);
        DownedSkySatellite = tag.GetBool(nameof(DownedSkySatellite));
        riftX = tag.GetInt("FirmamentRiftX");
    }

    internal static void BuildTerrain(bool existingWorld)
    {
        if (!InFirmament || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (TerrainVersion >= FirmamentTerrain.CurrentTerrainVersion)
            return;
        if (!FirmamentPort.TryBuild(existingWorld))
        {
            TerrainVersion = 5;
            FirmamentTerrain.BuildSky();
            return;
        }
        TerrainVersion = FirmamentTerrain.CurrentTerrainVersion;
        if (existingWorld && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    internal static bool ForceRebuildFirmament()
    {
        if (!InFirmament || Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        if (!FirmamentPort.TryBuild(existing: true))
            return false;
        TerrainVersion = FirmamentTerrain.CurrentTerrainVersion;
        SkyAi.SkyAiWorldSystem.EnsureSites();
        if (Main.netMode == NetmodeID.Server)
            Netplay.ResetSections();
        Vector2 plaza = new(FirmamentPort.Plaza * 16 + 8, FirmamentPort.Street * 16);
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead)
                continue;
            Vector2 spot = new(plaza.X - player.width / 2f, plaza.Y - player.height);
            if (Main.netMode == NetmodeID.Server)
                RemoteClient.CheckSection(player.whoAmI, spot);
            player.velocity = Vector2.Zero;
            player.Teleport(spot, TeleportationStyleID.DebugTeleport);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, player.whoAmI,
                    spot.X, spot.Y, TeleportationStyleID.DebugTeleport);
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        return true;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(FirmamentShattered);
        writer.Write(MainWorldRemnantsGenerated);
        writer.Write(DownedSkySatellite);
        writer.Write((byte)(InFirmament ? Math.Clamp(TerrainVersion, 0, byte.MaxValue) : 0));
    }

    public override void NetReceive(BinaryReader reader)
    {
        FirmamentShattered = reader.ReadBoolean();
        MainWorldRemnantsGenerated = reader.ReadBoolean();
        DownedSkySatellite = reader.ReadBoolean();
        // WorldIO supplies a length-delimited stream for each system. Older frames ended here.
        TerrainVersion = reader.BaseStream.Position < reader.BaseStream.Length ? reader.ReadByte() : 0;
    }

    public override void PostUpdateWorld()
    {
        if (!InFirmament || FirmamentPort.EndlessSea || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Liquid.skipCount++;
        if (Liquid.skipCount > 1)
        {
            Liquid.UpdateLiquid();
            Liquid.skipCount = 0;
        }
    }

    public override void PostUpdatePlayers()
    {
        if (!SkyAi.SkyAiWorldSystem.HiddenArcades || Main.gameMenu && Main.netMode != NetmodeID.Server)
            return;

        // Ghosts skip the movement hook. Portals and incoming player positions can also bypass it.
        float top = FirmamentTerrain.SkyTop * 16f;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.position.Y >= top || PortRegistry.InHall(player) || !SkyAi.SkyAiEncounterSystem.Online(player))
                continue;
            if (player.ghost)
            {
                player.position.Y = top;
                player.velocity.Y = Math.Max(0f, player.velocity.Y);
                continue;
            }
            if (player.dead || Main.netMode == NetmodeID.MultiplayerClient || !TryReturnBelowCeiling(player, out Vector2 spot))
                continue;
            if (Main.netMode == NetmodeID.Server)
                RemoteClient.CheckSection(player.whoAmI, spot);
            player.velocity.Y = Math.Max(0f, player.velocity.Y);
            player.Teleport(spot, TeleportationStyleID.RodOfDiscord);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, player.whoAmI, spot.X, spot.Y, TeleportationStyleID.RodOfDiscord);
        }
    }

    private static bool TryReturnBelowCeiling(Player player, out Vector2 spot)
    {
        bool Clear(Vector2 at) => !Collision.SolidCollision(at, player.width, player.height) &&
            !Collision.WetCollision(at, player.width, player.height) &&
            !Collision.AnyHurtingTiles(at, player.width, player.height);

        // Prefer the same X, then try the spawn point and its surroundings.
        for (int y = FirmamentTerrain.SkyTop; y < FirmamentTerrain.LandingY; y++)
        {
            spot = new(player.position.X, y * 16f);
            if (Clear(spot))
                return true;
        }
        for (int i = 0; i < Main.maxTilesX - 100; i++)
        {
            int x = FirmamentTerrain.LandingX + (i % 2 == 0 ? i / 2 : -(i + 1) / 2);
            spot = new(x * 16 + 8 - player.width / 2f, FirmamentTerrain.LandingY * 16 - player.height);
            if (Clear(spot))
                return true;
        }
        spot = default;
        return false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu && Main.netMode != NetmodeID.Server)
            return;

        if (Main.netMode != NetmodeID.MultiplayerClient && InMainWorld && NPC.downedMoonlord && !FirmamentShattered)
            Shatter();

        if (!FirmamentShattered && !InFirmament)
            return;

        if (Travel == null)
        {
            if (Main.netMode != NetmodeID.Server)
            {
                if (Main.LocalPlayer.position.Y > Ceiling + 160)
                    prompted = false;
                if (!prompted && Main.LocalPlayer.position.Y <= Ceiling)
                {
                    prompted = true;
                    Tell(Main.LocalPlayer, "Missing");
                }
            }
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient || (!InMainWorld && !InFirmament))
            return;

        if (Main.netMode == NetmodeID.Server && InMainWorld)
        {
            for (int i = 0; i < Main.maxPlayers; i++)
            {
                if (Departures[i] == null)
                    continue;
                RemoteClient client = Netplay.Clients[i];
                if (client.Socket != Departures[i])
                {
                    Departures[i] = null;
                    LeftMainServer[i] = false;
                }
                else if (client.State < 10)
                {
                    LeftMainServer[i] = true;
                }
            }
        }

        // TODO(AlohaHenry): 天穹世界改版期间暂时停用入场自动刷出狙击卫星，后续重新启用。
        // bool needSatellite = InFirmament && !DownedSkySatellite && !NPC.AnyNPCs(ModContent.NPCType<SkySatellite>());
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead)
                continue;
            int id = player.whoAmI;
            if (Main.netMode == NetmodeID.Server && Netplay.Clients[id].State != 10)
                continue;

            // if (needSatellite && !player.ghost)
            // {
            //     needSatellite = false;
            //     int slot = NPC.NewNPC(player.GetSource_Misc("FirmamentOrbit"), FirmamentTerrain.LandingX * 16,
            //         SkySatellite.OrbitY + SkySatellite.HullHeight / 2, ModContent.NPCType<SkySatellite>(), Target: id);
            //     if (slot < Main.maxNPCs)
            //     {
            //         Main.npc[slot].netUpdate = true;
            //         Broadcast("SatelliteLock");
            //     }
            // }

            FirmamentTraveler traveler = player.GetModPlayer<FirmamentTraveler>();
            if (InMainWorld && (Returning || (Departures[id] != null && LeftMainServer[id])))
            {
                // SubworldLibrary keeps the same socket while the main server's player is inactive.
                bool sameConnection = Returning || Departures[id] == Netplay.Clients[id].Socket;
                Returning = false;
                Departures[id] = null;
                LeftMainServer[id] = false;
                if (sameConnection)
                {
                    Land(player);
                    traveler.Cooldown = 300;
                }
            }

            if (traveler.Cooldown > 0)
            {
                traveler.Cooldown--;
                continue;
            }
            if ((InMainWorld && !player.ghost && player.position.Y <= Ceiling) ||
                (InFirmament && player.position.Y >= (Main.maxTilesY - 60) * 16f) ||
                (FirmamentPort.EndlessSea && player.Bottom.Y >= FirmamentPort.Floor * 16f))
                Cross(player);
        }
    }

    internal static void SetSatelliteForTesting(bool downed)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !InFirmament)
            return;

        DownedSkySatellite = downed;
        if (downed)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.ModNPC is not SkySatellite)
                    continue;
                npc.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            }
            foreach (Projectile shot in Main.ActiveProjectiles)
            {
                if (shot.ModProjectile is not SatelliteBeam)
                    continue;
                shot.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.KillProjectile, number: shot.identity, number2: shot.owner);
            }
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    internal static void DefeatSatellite()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !InFirmament || DownedSkySatellite)
            return;
        DownedSkySatellite = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        Broadcast("SatelliteDown");
    }

    internal static void UsePrism(Player player, bool travel)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.CCed || player.noItems ||
            (Main.netMode == NetmodeID.Server && Netplay.Clients[player.whoAmI].State != 10) ||
            player.HeldItem.type != ModContent.ItemType<FirmamentDebugPrism>() ||
            (!InMainWorld && !InFirmament))
            return;

        FirmamentTraveler traveler = player.GetModPlayer<FirmamentTraveler>();
        if (traveler.PrismDelay > 0)
            return;
        traveler.PrismDelay = 20;
        if (!travel)
        {
            if (InMainWorld)
                Shatter();
            else
                Announce(true);
        }
        else if (InFirmament)
            Cross(player);
        else if (!FirmamentShattered)
            Tell(player, "Sealed");
        else if (Travel == null)
            Tell(player, "Missing");
        else
            Cross(player);
    }

    private static void Shatter()
    {
        bool replay = FirmamentShattered;
        FirmamentShattered = true;
        if (!MainWorldRemnantsGenerated)
            MainWorldRemnantsGenerated = FirmamentTerrain.TryBuildRemnants(out riftX);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        Announce(replay);
        if (!MainWorldRemnantsGenerated)
            Broadcast("Crowded");
    }

    private static void Announce(bool replay)
    {
        Broadcast(replay ? "Replay" : "Shatter");
        if (Main.netMode == NetmodeID.Server)
            PacketHandler.Notify(PacketType.FirmamentBurst);
        else
            FirmamentEffects.Play();
    }

    private static void Broadcast(string key)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(TextKey + key), Glow);
        else
            Main.NewText(Language.GetTextValue(TextKey + key), Glow);
    }

    private static void Tell(Player player, string key)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(TextKey + key), Glow, player.whoAmI);
        else
            Main.NewText(Language.GetTextValue(TextKey + key), Glow);
    }

    private static void Cross(Player player)
    {
        player.GetModPlayer<FirmamentTraveler>().Cooldown = 120;
        if (InMainWorld)
        {
            int id = player.whoAmI;
            Travel.Enter(id);
            if (Main.netMode == NetmodeID.Server && !player.active)
            {
                Departures[id] = Netplay.Clients[id].Socket;
                LeftMainServer[id] = false;
            }
        }
        else if (InFirmament)
        {
            if (Main.netMode == NetmodeID.Server)
            {
                SkyAi.SkyAiEncounterSystem.Leave(player);
                PacketHandler.Notify(PacketType.FirmamentExit, player.whoAmI);
            }
            else
                Exit();
        }
    }

    internal static void Exit()
    {
        if (InFirmament)
        {
            SkyAi.SkyAiEncounterSystem.AbortLocal();
            Travel.Exit();
        }
    }

    private static void Land(Player player)
    {
        int center = riftX > 0 ? riftX : Main.maxTilesX / 2;
        for (int step = 0; step < 120; step++)
        {
            int x = center + (step % 2 == 0 ? step : -step) * 2;
            if (!WorldGen.InWorld(x, 60, 48))
                continue;
            Vector2 spot = new(x * 16 - player.width / 2, 960);
            if (Collision.SolidCollision(spot, player.width, player.height + 32, true) ||
                Collision.WetCollision(spot, player.width, player.height + 32))
                continue;
            int id = player.whoAmI;
            if (Main.netMode == NetmodeID.Server)
                RemoteClient.CheckSection(id, spot);
            player.velocity = Vector2.Zero;
            player.Teleport(spot, TeleportationStyleID.RodOfDiscord);
            player.fallStart = 60;
            player.AddBuff(BuffID.Featherfall, 600);
            if (Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, id, spot.X, spot.Y, TeleportationStyleID.RodOfDiscord);
                NetMessage.SendData(MessageID.AddPlayerBuff, id, -1, null, id, BuffID.Featherfall, 600);
            }
            return;
        }
        Tell(player, "Blocked");
    }
}

public sealed class FirmamentTraveler : ModPlayer
{
    internal int Cooldown;
    internal int PrismDelay;

    public override bool CanBeTeleportedTo(Vector2 teleportPosition, string context) =>
        !SkyAi.SkyAiWorldSystem.HiddenArcades || teleportPosition.Y >= FirmamentTerrain.SkyTop * 16f ||
        PortRegistry.InHall((teleportPosition + Player.Size / 2).ToTileCoordinates());

    public override void PreUpdateMovement()
    {
        if (!SkyAi.SkyAiWorldSystem.HiddenArcades || PortRegistry.InHall(Player))
            return;
        float top = FirmamentTerrain.SkyTop * 16f;
        if (Player.position.Y >= top)
            Player.velocity.Y = Math.Max(Player.velocity.Y, top - Player.position.Y);
    }

    public override void PostUpdateEquips()
    {
        if (ShatteredFirmamentSystem.InFirmament && !PortRegistry.InHall(Player) &&
            (!FirmamentPort.Active || Player.Center.Y < 850 * 16 || Player.Center.Y > 1140 * 16))
            Player.slowFall = true;
    }

    public override void PostUpdate()
    {
        if (PrismDelay > 0)
            PrismDelay--;
    }
}
