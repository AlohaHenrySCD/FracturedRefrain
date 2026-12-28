using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode.ForgeArms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed class RefitPanel : ModSystem
{
    private readonly Rectangle[] cards = new Rectangle[4];
    private readonly string[] titles = new string[4], effects = new string[4];
    private Rectangle panel;
    private Grimm smith;
    private ForgeWeapon displayed;
    private bool held;
    private int columnWidth;
    private GameCulture culture;

    public override void ClearWorld()
    {
        smith = null;
        displayed = null;
        held = false;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu) return;
        Player player = Main.LocalPlayer;
        int slot = player.talkNPC;
        bool click = !held && Main.hasFocus && Main.mouseLeft;
        held = Main.mouseLeft || !Main.hasFocus;
        smith = null;
        if ((uint)slot >= Main.maxNPCs || Main.hideUI || Main.mapFullscreen || Main.playerInventory ||
            !Main.npc[slot].active || Main.npc[slot].ModNPC is not Grimm grimm || grimm.Preview == null ||
            grimm.Preview != player.HeldItem.ModItem || player.dead || player.ghost) return;

        smith = grimm;
        // UpdateUI and the UI layer both use logical coordinates, including the mouse.
        int width = Math.Min(940, Main.screenWidth - 24);
        int height = Math.Min(236, Main.screenHeight / 2);
        panel = new Rectangle((Main.screenWidth - width) / 2, Main.screenHeight - height - 16, width, height);
        int cardWidth = (width - 44) / 4;
        if (displayed != smith.Preview || cardWidth != columnWidth || culture != Language.ActiveCulture)
        {
            culture = Language.ActiveCulture;
            displayed = smith.Preview;
            columnWidth = cardWidth;
            for (byte i = 0; i < cards.Length; i++)
            {
                string[] words = displayed.DescribeRefit(i).Split(" · ", 2);
                titles[i] = words[0];
                effects[i] = Wrap(words.Length == 2 ? words[1] : Grimm.Say("Stock"), cardWidth - 20);
            }
        }
        Point mouse = new(Main.mouseX, Main.mouseY);
        for (int i = 0; i < cards.Length; i++)
            cards[i] = new Rectangle(panel.Left + 10 + i * (cardWidth + 8), panel.Top + 40, cardWidth, height - 50);
        if (!panel.Contains(mouse)) return;
        player.mouseInterface = true;
        PlayerInput.LockVanillaMouseScroll(nameof(RefitPanel));
        if (!click) return;
        Main.mouseLeftRelease = false;
        for (byte i = 0; i < cards.Length; i++)
            if (cards[i].Contains(mouse))
            {
                smith.Install(i);
                return;
            }
    }

    private static string Wrap(string text, int width)
    {
        var lines = new List<string>();
        var font = FontAssets.MouseText.Value;
        while (font.MeasureString(text).X * .83f > width)
        {
            int cut = 1;
            while (cut < text.Length && font.MeasureString(text[..(cut + 1)]).X * .83f <= width) cut++;
            int space = text.LastIndexOf(' ', cut - 1);
            if (space > cut / 2) cut = space;
            lines.Add(text[..cut].TrimEnd());
            text = text[cut..].TrimStart();
        }
        lines.Add(text);
        return string.Join("\n", lines);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || smith == null || smith.Preview == null) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index,
            new LegacyGameInterfaceLayer("FracturedRefrain: Grimm refit", Draw, InterfaceScaleType.UI));
    }

    private bool Draw()
    {
        if (Main.netMode == NetmodeID.Server || smith?.Preview == null || smith.Preview != displayed ||
            Main.LocalPlayer.talkNPC != smith.NPC.whoAmI || Main.LocalPlayer.HeldItem.ModItem != displayed)
            return true;
        var batch = Main.spriteBatch;
        Point mouse = new(Main.mouseX, Main.mouseY);
        Utils.DrawInvBG(batch, panel, new Color(34, 29, 36, 250));
        Center(Main.LocalPlayer.HeldItem.Name, panel.Center.X, panel.Top + 20, panel.Width - 30, 28, Color.Wheat);
        for (int i = 0; i < cards.Length; i++)
        {
            Rectangle box = cards[i];
            bool active = displayed.Refit == i;
            bool hover = !smith.Waiting && box.Contains(mouse);
            Utils.DrawInvBG(batch, box, active ? new Color(36, 91, 89) :
                hover ? new Color(124, 72, 43) : new Color(61, 56, 66));
            int x = box.Center.X, width = box.Width - 16;
            Center(titles[i], x, box.Top + 19, width, 24, Color.Wheat);
            Center(effects[i], x, box.Center.Y, width, box.Height - 68, Color.White);
            string action = active ? "Current" : smith.Waiting ? "Pending" : "Fit";
            Center(Grimm.Say(action), x, box.Bottom - 18, width, 24, active ? Color.Aquamarine : Color.Gold);
        }
        return true;

        static void Center(string text, int x, int y, int width, int height, Color color)
        {
            Vector2 size = FontAssets.MouseText.Value.MeasureString(text);
            float scale = Math.Min(.93f, Math.Min(width / Math.Max(1, size.X), height / Math.Max(1, size.Y)));
            Utils.DrawBorderString(Main.spriteBatch, text, new Vector2(x, y + 4), color, scale, .5f, .5f);
        }
    }
}
