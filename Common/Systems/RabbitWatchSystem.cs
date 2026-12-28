using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Items.Tools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Systems;

public sealed class RabbitWatchSystem : ModSystem
{
    private static readonly uint?[] lastUse = new uint?[Main.maxPlayers];
    private static int pendingSlot = -1;
    private static int remaining;
    private const int Duration = 270;

    public override void ClearWorld()
    {
        Array.Clear(lastUse);
        pendingSlot = -1;
        remaining = 0;
    }

    private static bool HasWatch(Player player, int slot) =>
        player.active && !player.dead && !player.ghost && !player.CCed && !player.noItems &&
        (uint)slot < 50 && player.inventory[slot].type == ModContent.ItemType<StoppedPocketWatch>() &&
        player.inventory[slot].stack == 1;

    private static bool StartInspection(Player player, int slot)
    {
        if (!HasWatch(player, slot))
            return false;
        ref uint? last = ref lastUse[player.whoAmI];
        if (last.HasValue && unchecked(Main.GameUpdateCount - last.Value) < 45)
            return false;
        last = Main.GameUpdateCount;
        return true;
    }

    private static string Text(string key) => Language.GetTextValue("Mods.FracturedRefrain.RabbitWatch." + key);

    internal static void Inspect(Player player, int slot)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer || !StartInspection(player, slot))
            return;
        pendingSlot = -1;
        if (!ShatteredFirmamentSystem.InMainWorld || !ShimmerShore.TryFind(player, out _))
        {
            Main.NewText(Text("Closed"), Color.Wheat);
            return;
        }
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            InvestigationWorldSystem.TryRecord(InvestigationClue.ClockworkRabbitWatch);
            Open();
            return;
        }

        pendingSlot = slot;
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, slot);
        Send(PacketType.RabbitWatchInspect, slot, -1);
    }

    private static void Send(PacketType type, int slot, int recipient)
    {
        ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
        packet.Write((byte)type);
        packet.Write((byte)slot);
        packet.Send(recipient);
    }

    internal static void Handle(PacketType type, int whoAmI, int slot)
    {
        if (!ShatteredFirmamentSystem.InMainWorld)
            return;

        if (Main.netMode == NetmodeID.Server && type == PacketType.RabbitWatchInspect &&
            (uint)whoAmI < Main.maxPlayers && Netplay.Clients[whoAmI].State == 10)
        {
            Player player = Main.player[whoAmI];
            if (!StartInspection(player, slot) || !ShimmerShore.TryFind(player, out _))
                return;
            // Each inspection opens the watch, even after another player found the shared clue.
            InvestigationWorldSystem.TryRecord(InvestigationClue.ClockworkRabbitWatch);
            Send(PacketType.RabbitWatchOpen, slot, whoAmI);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient && type == PacketType.RabbitWatchOpen &&
            slot == pendingSlot && lastUse[Main.myPlayer] is uint last && unchecked(Main.GameUpdateCount - last) <= 240)
        {
            pendingSlot = -1;
            if (HasWatch(Main.LocalPlayer, slot) && ShimmerShore.TryFind(Main.LocalPlayer, out _))
                Open();
        }
    }

    private static void Open()
    {
        remaining = Duration;
        SoundEngine.PlaySound(SoundID.MenuOpen);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.Server && remaining > 0)
            remaining = Main.LocalPlayer.dead || !ShatteredFirmamentSystem.InMainWorld ? 0 : remaining - 1;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || remaining <= 0)
            return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Rabbit Watch", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        if (Main.netMode == NetmodeID.Server) return true;
        var art = ModContent.Request<Texture2D>("FracturedRefrain/Assets/UI/OpenRabbitWatch").Value;
        Vector2 center = new Vector2(Main.screenWidth / 2f, Main.screenHeight * 0.66f);
        float fade = Math.Clamp(Math.Min(Duration - remaining, remaining) / 18f, 0f, 1f);
        float scale = Math.Min(1f, Main.screenWidth / 440f);
        Main.spriteBatch.Draw(art, center, null, Color.White * fade, 0f, art.Size() / 2f, scale,
            SpriteEffects.None, 0f);
        Utils.DrawBorderString(Main.spriteBatch, Text("Time"), center + new Vector2(-91, 6) * scale,
            Color.Wheat * fade, 1.25f * scale, 0.5f, 0.5f);
        // Keep the lettering inside the clear enamel between the two gold leaves.
        var font = FontAssets.MouseText.Value;
        string inscription = Text("Inscription");
        int space = inscription.IndexOf(' ', inscription.Length / 2);
        if (space > 0 && font.MeasureString(inscription).X * 0.9f > 104f)
        {
            Line(inscription[..space], -6);
            Line(inscription[(space + 1)..], 18);
        }
        else
            Line(inscription, 6);
        return true;

        void Line(string text, int y)
        {
            Vector2 size = font.MeasureString(text);
            float zoom = Math.Min(0.9f, Math.Min(104f / size.X, 24f / size.Y));
            Utils.DrawBorderString(Main.spriteBatch, text, center + new Vector2(89, y) * scale,
                Color.Aquamarine * fade, zoom * scale, 0.5f, 0.5f);
        }
    }
}
