using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Items.Tools;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Harbor;

internal enum HarborAction : byte
{
    // Action 0 was the retired manual entry button. Keep the other wire IDs stable.
    Return = 1, Door, LeaveRoom, Restore, Service, Board, Sail, Turn, Land, Course, Ferry,
    TradeLeaf, TradeFlame, Socket, EnterArcade, LeaveArcade
}

public sealed class HarborSystem : ModSystem
{
    internal const string Key = "Mods.FracturedRefrain.Harbor.";
    private static bool generated;
    private const byte CurrentLayout = 6;
    internal static bool HasArcade => generated && layout >= 6;
    private static byte layout = CurrentLayout;
    internal static bool LegacyRooms => layout == 1;
    internal static bool Terraced => layout >= 3;
    internal static bool ExpandedRooms => layout == 3;
    internal static bool CompactQuay => layout >= 5;
    private static ushort damage;
    internal static bool Built { get; private set; }
    internal static bool Core { get; private set; }
    internal static byte Hull { get; private set; }
    internal static byte Sail { get; private set; }
    internal static byte Wear { get; private set; }

    internal static bool Broken(int id) => (damage & (1 << id)) != 0;
    internal static void MarkGenerated(bool arcade)
    {
        layout = arcade ? CurrentLayout : (byte)5;
        generated = true;
    }

    // Development access while the grove quest is on its own branch.
    public override void AddRecipes() => Recipe.Create(HarborArcade.LeafType)
        .AddIngredient(ItemID.Emerald).AddIngredient(ItemID.Waterleaf)
        .AddCondition(new Condition(Key + "PrismRecipe", () => Main.LocalPlayer.HasItem(
            ModContent.ItemType<FirmamentDebugPrism>())))
        .Register();

    public override void ClearWorld() => ResetWorld();

    internal static void ResetWorld()
    {
        generated = Built = Core = false;
        layout = CurrentLayout;
        damage = Hull = Sail = Wear = 0;
        HarborShip.Reset();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // SubworldLibrary can already point at the next world when saving the source.
        if (!generated)
            return;
        tag["HarborVersion"] = (int)layout;
        tag["Closed"] = (int)damage;
        tag["Built"] = Built;
        tag["Core"] = Core;
        tag["Hull"] = Hull;
        tag["Sail"] = Sail;
        tag["Wear"] = Wear;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        int version = tag.GetInt("HarborVersion");
        if (version is < 1 or > CurrentLayout)
            return;
        layout = (byte)version;
        generated = true;
        damage = (ushort)(tag.GetInt("Closed") & ((1 << HarborMap.Count) - 1));
        Built = tag.GetBool("Built");
        Core = Built && tag.GetBool("Core");
        Hull = (byte)(tag.GetByte("Hull") % 3);
        Sail = (byte)(tag.GetByte("Sail") % 4);
        Wear = Math.Min(tag.GetByte("Wear"), (byte)3);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(generated);
        if (!generated)
            return;
        writer.Write(damage);
        writer.Write(Built);
        writer.Write(Core);
        writer.Write(Hull);
        writer.Write(Sail);
        writer.Write(Wear);
        HarborShip.Write(writer);
        // Preserve the old one-byte flag values (v1 = true, v2 = false).
        writer.Write(layout == 2 ? (byte)0 : layout);
    }

    public override void NetReceive(BinaryReader reader)
    {
        if (!reader.ReadBoolean())
        {
            ResetWorld();
            return;
        }
        generated = true;
        damage = reader.ReadUInt16();
        Built = reader.ReadBoolean();
        Core = reader.ReadBoolean();
        Hull = reader.ReadByte();
        Sail = reader.ReadByte();
        Wear = reader.ReadByte();
        HarborShip.Read(reader);
        layout = reader.ReadByte() switch { 0 => 2, 1 => 1, 3 => 3, 4 => 4, 6 => 6, _ => 5 };
    }

    private static void Changed()
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    public override void PostUpdatePlayers()
    {
        if (!HarborMap.Active || Main.gameMenu && Main.netMode != NetmodeID.Server)
            return;

        HarborShip.Update();
        foreach (Player player in Main.ActivePlayers)
        {
            if (Main.netMode == NetmodeID.Server && Netplay.Clients[player.whoAmI].State != 10)
                continue;
            HarborPlayer traveler = player.GetModPlayer<HarborPlayer>();
            if (generated)
                traveler.Arrive();
            traveler.Constrain();
            if (Main.netMode != NetmodeID.MultiplayerClient && traveler.Room >= 0)
                Inspect(traveler.Room);
        }
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            // Inspect a single pair of perimeters per tick. Never regenerate a closed house on reload.
            Inspect((int)(Main.GameUpdateCount % HarborMap.Count));
        }
    }

    private static void Inspect(int id)
    {
        if (!Broken(id) && !HarborCity.Intact(id))
        {
            damage |= (ushort)(1 << id);
            Changed();
        }
    }

    internal static bool Near(Player player, Point floor, int range = 6) =>
        Vector2.DistanceSquared(player.Bottom, new Vector2(floor.X * 16 + 8, floor.Y * 16)) <= range * range * 256;

    internal static void Work(byte id) => Request(HarborAction.Service, id);

    internal static void Request(HarborAction action, byte argument = 0)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            Handle(Main.LocalPlayer, action, argument);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = HarborPackets.Create(PacketType.HarborRequest);
            packet.Write((byte)action);
            packet.Write(argument);
            packet.Send();
        }
    }

    internal static void ReturnToMain(Player player)
    {
        if (Main.netMode == NetmodeID.Server)
            PacketHandler.Notify(PacketType.HarborExit, player.whoAmI);
        else if (Main.netMode == NetmodeID.SinglePlayer)
            HarborMap.Travel.Exit();
    }

    internal static void Handle(Player player, HarborAction action, byte argument)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead || player.ghost ||
            player.CCed || (Main.netMode == NetmodeID.Server && Netplay.Clients[player.whoAmI].State != 10))
            return;
        HarborPlayer traveler = player.GetModPlayer<HarborPlayer>();
        if (traveler.Delay > 0 || !HarborMap.Active || !generated || action is < HarborAction.Return or > HarborAction.LeaveArcade)
            return;
        traveler.Delay = 10;
        if (traveler.InArcade)
        {
            if (action == HarborAction.LeaveArcade && argument == 0 && Near(player, HarborArcade.Entry))
                traveler.Leave();
            return;
        }
        if (traveler.Room >= 0)
        {
            int id = traveler.Room;
            if (argument != id)
                return;
            if (id == HarborStranger.Inn && action is HarborAction.TradeLeaf or HarborAction.TradeFlame)
            {
                Inspect(id);
                HarborArcade.Trade(player, action);
                return;
            }
            if (action == HarborAction.LeaveRoom && (Broken(id) || Near(player, HarborCity.Entry(id))))
                traveler.Leave();
            if (action == HarborAction.Service && id >= 8 && Near(player, HarborCity.Resident(id), 10))
            {
                Inspect(id);
                if (!Broken(id) && HarborResident.OnDuty(id))
                    Service(player, id);
            }
            return;
        }
        if (action is HarborAction.Board or HarborAction.Sail or HarborAction.Turn or HarborAction.Land
            or HarborAction.Course or HarborAction.Ferry)
        {
            HarborShip.Handle(traveler, action, argument);
            return;
        }
        if (traveler.Sailing || traveler.Region != 0)
            return;
        if (action is HarborAction.Socket or HarborAction.EnterArcade)
        {
            if (argument == 0 && HasArcade && traveler.CanLight)
                traveler.UseSocket(action);
            return;
        }
        if (action == HarborAction.Return && argument == 0 && Near(player, HarborMap.ReturnGate))
        {
            ReturnToMain(player);
            return;
        }
        if (argument >= HarborMap.Count || !Near(player, HarborCity.Door(argument)))
            return;
        Inspect(argument);
        if (action == HarborAction.Door && !Broken(argument))
            traveler.Enter(argument);
        if (action == HarborAction.Restore && Broken(argument))
        {
            foreach (Player other in Main.ActivePlayers)
                if (other.GetModPlayer<HarborPlayer>().Room == argument && !other.dead)
                {
                    Tell(player, "Occupied");
                    return;
                }
            HarborCity.Repair(argument);
            if (!HarborCity.Intact(argument))
            {
                Tell(player, "Obstructed");
                return;
            }
            damage &= (ushort)~(1 << argument);
            Changed();
            Tell(player, "Restored");
        }
    }

    private static void Service(Player player, int id)
    {
        if (id == 13)
        {
            Tell(player, !Built ? "NeedHull" : !Core ? "NeedCore" : "Directions");
            return;
        }
        if (id != 8 && !Built)
        {
            Tell(player, "NeedHull");
            return;
        }
        if (HarborShip.Occupied || HarborShip.Region != 0 && id != 12)
        {
            Tell(player, "Away");
            return;
        }
        switch (id)
        {
            case 8:
                Tell(player, !Built ? "Built" : "Repaired");
                Built = true;
                Wear = 0;
                break;
            case 9:
                Hull = (byte)((Hull + 1) % 3);
                Tell(player, "ChangedHull");
                break;
            case 10:
                Sail = (byte)((Sail + 1) % 4);
                Tell(player, "ChangedSail");
                break;
            case 11:
                Core = true;
                Tell(player, "Equipped");
                break;
            case 12:
                HarborShip.Reset();
                Tell(player, "Recalled");
                break;
        }
        Changed();
    }

    internal static void LogVoyage()
    {
        if (Wear < 3)
            Wear++;
        Changed();
    }

    internal static void Tell(Player player, string key)
    {
        Color color = new(165, 238, 240);
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Key + key), color, player.whoAmI);
        else
            Main.NewText(Language.GetTextValue(Key + key), color);
    }
}
