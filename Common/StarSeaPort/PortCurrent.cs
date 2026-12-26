using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.StarSeaPort.FirmamentPort;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class PortCurrent : ModPlayer
{
    internal const int Left = West + 80, Right = East - 80;
    private int crossing, stranded;

    public override void Load() => PacketHandler.Register(PacketType.PortCurrent, Receive);

    public override bool CanBeTeleportedTo(Vector2 position, string context)
    {
        if (!EndlessSea)
            return true;
        Vector2 center = position + Player.Size / 2;
        return PortRegistry.InHall(center.ToTileCoordinates()) ||
            center.X >= Left * 16 && center.X <= Right * 16 && position.Y >= FirmamentTerrain.SkyTop * 16 &&
            position.Y + Player.height < Floor * 16;
    }

    public override void ModifyScreenPosition()
    {
        if (!EndlessSea || Main.gameMenu || PortRegistry.InHall(Player))
            return;
        Vector2 inset = Main.GameViewMatrix.Translation;
        Main.screenPosition.X = Math.Clamp(Main.screenPosition.X, 12 * 16 - inset.X,
            2778 * 16 - Main.screenWidth + inset.X);
        Main.screenPosition.Y = Math.Min(Main.screenPosition.Y, (Floor + 20) * 16 - Main.screenHeight + inset.Y);
    }

    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || !SkyAiEncounterSystem.Alive(Player))
            return;
        // A player inside a detached hall cannot speak to the registrar.
        if (PortRegistry.InHall(Player))
        {
            foreach (PortSite site in PortRegistry.Sites)
                if (site.Inside.Contains(Player.Center.ToTileCoordinates()))
                {
                    if (PortPassage.Usable(site.Doors[0]) && PortPassage.Usable(site.Doors[1]))
                        stranded = 0;
                    else if (++stranded >= 120)
                        Recall();
                    break;
                }
            return;
        }
        stranded = 0;
        if (!EndlessSea || Player.position.Y < FirmamentTerrain.SkyTop * 16 || Player.Bottom.Y >= Floor * 16)
            return;
        // Ignore old client movement packets still in flight after a crossing.
        if (crossing > 0)
        {
            crossing--;
            return;
        }
        float x = Player.Center.X / 16;
        if (x >= Left && x <= Right)
            return;
        Vector2 target = Player.position;
        target.X += (x < Left ? Loop : -Loop) * 16;
        if (target.X < West * 16 || target.X > East * 16)
        {
            Recall();
            return;
        }
        while (target.Y >= FirmamentTerrain.SkyTop * 16 && !Clear(target))
            target.Y -= 16;
        if (target.Y < FirmamentTerrain.SkyTop * 16)
        {
            Recall();
            return;
        }
        crossing = 30;
        if (Main.netMode == NetmodeID.Server)
            RemoteClient.CheckSection(Player.whoAmI, target);
        Shift(target);
        if (Main.netMode == NetmodeID.Server)
        {
            ModPacket packet = Mod.GetPacket();
            packet.Write((byte)PacketType.PortCurrent);
            packet.Write((byte)Player.whoAmI);
            packet.Write(target.X);
            packet.Write(target.Y);
            packet.Send();
        }
    }

    private bool Clear(Vector2 at) => !Collision.SolidCollision(at, Player.width, Player.height)
        && !Collision.AnyHurtingTiles(at, Player.width, Player.height)
        && !Collision.LavaCollision(at, Player.width, Player.height);

    private void Recall()
    {
        for (int rise = 0; rise <= 60; rise++)
        {
            Vector2 spot = new(Plaza * 16 + 8 - Player.width / 2f, (Street - rise) * 16 - Player.height);
            if (!Clear(spot))
                continue;
            if (Main.netMode == NetmodeID.Server)
                RemoteClient.CheckSection(Player.whoAmI, spot);
            Player.RemoveAllGrapplingHooks();
            Player.velocity = Vector2.Zero;
            Player.Teleport(spot, TeleportationStyleID.DebugTeleport);
            Player.fallStart = Player.fallStart2 = (int)spot.Y / 16;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, Player.whoAmI,
                    spot.X, spot.Y, TeleportationStyleID.DebugTeleport);
            return;
        }
    }

    private static void Receive(BinaryReader reader, int who, int size)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || size != 10 || !EndlessSea)
            return;
        int id = reader.ReadByte();
        Vector2 target = new(reader.ReadSingle(), reader.ReadSingle());
        if (id >= Main.maxPlayers || !Main.player[id].active ||
            !(target.X >= West * 16 && target.X <= East * 16 &&
              target.Y >= FirmamentTerrain.SkyTop * 16 && target.Y < Floor * 16))
            return;
        Main.player[id].GetModPlayer<PortCurrent>().Shift(target);
    }

    private void Shift(Vector2 spot)
    {
        Vector2 delta = spot - Player.position;
        Player.RemoveAllGrapplingHooks();
        Player.position = Player.oldPosition = spot;
        Player.fallStart = Player.fallStart2 = (int)spot.Y / 16;
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            return;
        Main.screenPosition += delta;
        Main.screenLastPosition += delta;
        Main.renderNow = true;
    }
}
