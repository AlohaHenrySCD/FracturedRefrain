using System;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode;

public sealed class UnderworldPass : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 30;
        Item.rare = ItemRarityID.Pink;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<EmberAsh>(20)
        .AddIngredient(ItemID.HellstoneBar, 3).AddTile(TileID.Hellforge).AddCondition(Condition.Hardmode).Register();

    public override bool AltFunctionUse(Player player) => true;
    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return true;
        byte action = (byte)(player.altFunctionUse == 2 ? 1 : 0);
        if (Main.netMode == NetmodeID.SinglePlayer)
            UnderworldTransit.Use(player, action);
        else
        {
            ModPacket message = Mod.GetPacket();
            message.Write((byte)PacketType.UnderworldTransit);
            message.Write(action);
            message.Send();
        }
        return true;
    }
}

// The last station is shared by the group, in this world only. No destination travels in the request.
public sealed class UnderworldTransit : ModSystem
{
    private static Point station;
    internal static Point Station => station;
    private static readonly (Player Owner, Point Target, ulong Until)[] confirmations =
        new (Player, Point, ulong)[Main.maxPlayers];
    private static readonly ulong[] readyAt = new ulong[Main.maxPlayers];
    public override void ClearWorld()
    {
        station = default;
        Array.Clear(readyAt);
        Array.Clear(confirmations);
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (station != default) tag["HellStation"] = station;
    }

    public override void LoadWorldData(TagCompound tag) => station = tag.Get<Point>("HellStation");

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(station.X);
        writer.Write(station.Y);
    }

    public override void NetReceive(BinaryReader reader) => station = new Point(reader.ReadInt32(), reader.ReadInt32());

    private static bool Safe(Player p, Vector2 pos) =>
        pos.Y >= Main.UnderworldLayer * 16 && WorldGen.InWorld((int)pos.X / 16, (int)pos.Y / 16, 12)
        && !Collision.SolidCollision(pos, p.width, p.height)
        && !Collision.LavaCollision(pos, p.width, p.height)
        && Collision.SolidCollision(pos + Vector2.UnitY * 4, p.width, p.height, true);

    internal static void Use(Player p, byte action)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !Main.hardMode || !p.active || p.dead || p.ghost || p.CCed || p.noItems || action > 1 ||
            p.HeldItem.ModItem is not UnderworldPass || Main.GameUpdateCount < readyAt[p.whoAmI])
            return;
        readyAt[p.whoAmI] = Main.GameUpdateCount + 25;
        var pending = confirmations[p.whoAmI];
        confirmations[p.whoAmI] = default;
        void Tell(string key)
        {
            string text = "Mods.FracturedRefrain.Transit." + key;
            if (Main.netMode == NetmodeID.Server)
                Terraria.Chat.ChatHelper.SendChatMessageToClient(NetworkText.FromKey(text), Color.Orange, p.whoAmI);
            else Main.NewText(Language.GetTextValue(text), Color.Orange);
        }

        if (NightShift.NightShiftSystem.Active || Foundry.FurnaceTrial.Active)
        {
            Tell("Busy");
            return;
        }
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss || (!npc.friendly && npc.damage > 0 && npc.WithinRange(p.Center, Foundry.WorkshopRules.ThreatRadius)))
            {
                Tell("Busy");
                return;
            }
        if (action == 1)
        {
            Point here = p.position.ToPoint();
            if (p.mount.Active || !Safe(p, here.ToVector2()))
            {
                Tell("Unsafe");
                return;
            }
            if (station != default && station != here && Main.netMode == NetmodeID.Server &&
                !Foundry.WorkshopRules.ConfirmMove(pending.Owner == p, pending.Target == here, Main.GameUpdateCount, pending.Until))
            {
                confirmations[p.whoAmI] = (p, here, Main.GameUpdateCount + 300);
                Tell("Confirm");
                return;
            }
            station = here;
            Array.Clear(confirmations);
            if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
            Tell("Bound");
            return;
        }

        Vector2 target = station.ToVector2();
        if (p.mount.Active || !Safe(p, target) || !GrandLibraryProtectionSystem.CanBlink(p, target.ToTileCoordinates()))
        {
            Tell("Unsafe");
            return;
        }
        if (Main.netMode == NetmodeID.Server)
            RemoteClient.CheckSection(p.whoAmI, target);
        p.RemoveAllGrapplingHooks();
        p.Teleport(target, TeleportationStyleID.RodOfDiscord);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, p.whoAmI, target.X, target.Y, TeleportationStyleID.RodOfDiscord);
    }
}
