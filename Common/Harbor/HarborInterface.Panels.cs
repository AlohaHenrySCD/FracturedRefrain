using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;

namespace FracturedRefrain.Common.Harbor;

public sealed partial class HarborInterface
{
    private static readonly Color Teal = new(31, 81, 98);
    private static readonly Color Slate = new(43, 59, 84);
    private static readonly Color Muted = new(154, 177, 194);
    private static bool opening, chartOpen;
    internal static bool InYard { get; private set; }
    private static int tab, target, candidate;
    private static ShipSlot selected;
    private static float scale;
    private static int left, top;
    private static int X(int x) => left + (int)MathF.Round(x * scale);
    private static int Y(int y) => top + (int)MathF.Round(y * scale);
    private static Rectangle Area(int x, int y, int w, int h) =>
        new(X(x), Y(y), Math.Max(1, X(x + w) - X(x)), Math.Max(1, Y(y + h) - Y(y)));
    private static void Box(int x, int y, int w, int h, Color c) => Fill(Area(x, y, w, h), c);
    private static void Caption(string text, int x, int y, int w, Color color) =>
        Label(text, X(x), Y(y), color, (int)(w * scale), scale);
    private static string Format(string key, params object[] args) => Language.GetTextValue(HarborSystem.Key + key, args);

    // Vanilla still indexes talkNPC immediately after the chat callback.
    internal static void OpenYard() => opening = true;
    public override void ClearWorld() => opening = InYard = chartOpen = false;

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !HarborMap.Active)
            return;
        Player player = Main.LocalPlayer;
        var visit = player.GetModPlayer<HarborPlayer>();
        if (opening)
        {
            opening = false;
            if (Shipyard.Available(player))
            {
                Main.npcChatText = "";
                player.SetTalkNPC(-1);
                Main.playerInventory = false;
                InYard = true;
                tab = HarborSystem.Built ? 1 : 0;
                selected = ShipSlot.Bow;
                candidate = 0;
            }
        }
        if (InYard && !Shipyard.Available(player))
            InYard = false;
        if (chartOpen && (visit.Sailing ? !HarborShip.Docked : !AtPier(visit)))
            chartOpen = false;
        if (player.dead || player.ghost || player.talkNPC >= 0 || Main.playerInventory || Main.mapFullscreen)
            chartOpen = InYard = false;
    }

    private static bool Click(Rectangle box)
    {
        if (!box.Contains(Main.mouseX, Main.mouseY))
            return false;
        Main.LocalPlayer.mouseInterface = true;
        if (!Main.mouseLeft || !Main.mouseLeftRelease || Shipyard.Busy)
            return false;
        Main.mouseLeftRelease = false;
        SoundEngine.PlaySound(SoundID.MenuTick);
        return true;
    }

    private static bool Choice(Rectangle box, string text, bool enabled = true, bool active = false, float size = 1)
    {
        bool hover = enabled && box.Contains(Main.mouseX, Main.mouseY);
        Color edge = !enabled ? Slate : active ? Brass : hover ? Foam : new Color(70, 121, 148);
        Fill(box, edge);
        box.Inflate(-2, -2);
        Fill(box, enabled && (active || hover) ? Teal : Ink);
        Label(text, box.Center.X, box.Center.Y, !enabled ? Muted : active ? Brass : Foam, box.Width, size);
        return enabled && Click(box);
    }

    private static bool Pick(int x, int y, int w, string title, bool enabled = true, bool active = false) =>
        Choice(Area(x, y, w, 38), title, enabled, active, scale);

    private static bool Panel(string title)
    {
        scale = Math.Min(1, Math.Min((Main.screenWidth - 24) / 820f, (Main.screenHeight - 24) / 500f));
        left = (Main.screenWidth - (int)(820 * scale)) / 2;
        top = (Main.screenHeight - (int)(500 * scale)) / 2;
        Main.LocalPlayer.mouseInterface = true;
        Fill(new(0, 0, Main.screenWidth, Main.screenHeight), Color.Black * .4f);
        Box(0, 0, 820, 500, Brass);
        Box(2, 2, 816, 496, Ink);
        Box(10, 10, 800, 480, Slate);
        Box(11, 11, 798, 478, new(10, 22, 43));
        Box(28, 56, 764, 2, Slate);
        Caption(title, 410, 33, 610, Brass);
        if (Pick(752, 15, 44, "×"))
        {
            InYard = chartOpen = false;
            return false;
        }
        return true;
    }

    private static string Core => Text(HarborSystem.Core ? "CoreOn" : "CoreOff");
    private static string Style => Text("Hull" + HarborSystem.Hull) + "  ·  " + Text("Sail" + HarborSystem.Sail);
    private static string Condition => Format("Condition", HarborSystem.Wear,
        ShipModRegistry.Count);

    private static void Preview(int cx, int sea)
    {
        void Stroke(int x, int y, int x2, int y2, Color color, int size)
        {
            Vector2 d = new(X(x2) - X(x), Y(y2) - Y(y));
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Vector2(X(x), Y(y)), new Rectangle(0, 0, 1, 1),
                color, d.ToRotation(), Vector2.Zero, new Vector2(d.Length(), size * scale), SpriteEffects.None, 0);
        }
        void Star(int x, int y, Color color)
        {
            Box(x - 8, y - 1, 16, 2, color);
            Box(x - 1, y - 10, 2, 20, color);
            Box(x - 3, y - 3, 6, 6, Color.White);
        }
        Box(cx - 132, sea, 264, 2, Teal);
        float time = Main.GlobalTimeWrappedHourly;
        HarborView.DrawShip(cx, sea, time, new(HarborSystem.Hull, HarborSystem.Sail, HarborSystem.Wear),
            Box, Stroke, Star);
        HarborView.DrawParts(X(cx), Y(sea), time, scale);
    }

    private static void DrawYard(Player player)
    {
        if (!Panel(Text("Yard")))
            return;
        for (int i = 0; i < 3; i++)
            if (Pick(30 + 256 * i, 70, 248, Text("Tab" + i), true, tab == i))
                tab = i;
        Caption(Core + "    /    " + Style, 410, 132, 760, Foam);
        if (tab == 1)
        {
            DrawMods(player);
            return;
        }
        Preview(222, 361);
        Caption(Condition, 222, 407, 370, Muted);
        bool enough = true;
        if (tab == 0)
        {
            int y = 169;
            foreach (var (type, count) in Shipyard.Materials)
            {
                int have = Shipyard.Count(player, type);
                enough &= have >= count;
                Box(418, y, 372, 48, Slate);
                Main.instance.LoadItem(type);
                var icon = TextureAssets.Item[type].Value;
                Main.spriteBatch.Draw(icon, new Vector2(X(448), Y(y + 24)), null, Color.White,
                    0, icon.Size() / 2, scale, SpriteEffects.None, 0);
                Caption(Lang.GetItemNameValue(type), 574, y + 24, 210, Foam);
                Caption($"{have} / {count}", 730, y + 24, 112, have >= count ? Brass : Color.Salmon);
                y += 56;
            }
            Caption(Text("Price"), 604, 364, 390, Brass);
            if (Pick(440, 390, 324, Text(HarborSystem.Built ? "Complete" : "Build"),
                !HarborSystem.Built && enough && Shipyard.Empty))
                HarborSystem.Request(HarborAction.Build, Shipyard.Room);
        }
        else
        {
            Caption(Text("RepairInfo"), 600, 218, 390, Foam);
            Caption(Text("RepairOde"), 600, 258, 390, Muted);
            if (Pick(438, 313, 324, Text("Repair"), HarborSystem.Built && Shipyard.Empty && HarborSystem.Wear > 0))
                HarborSystem.Work(Shipyard.Room);
        }
        Caption(Text(Shipyard.Busy ? "Pending" : !HarborSystem.Built ? "Supply" :
            !Shipyard.Empty ? "Away" : HarborSystem.Core ? "Directions" : "NeedCore"), 410, 461, 760, Brass);
    }

    private static void Badge(int x, int y, ShipSlot slot)
    {
        for (int i = -5; i <= 5; i++)
        {
            int d = Math.Abs(i);
            switch (slot)
            {
                case ShipSlot.Bow:
                    Box(x + 6 - d * 2, y + i * 2, 5, 2, Brass);
                    Box(x - 3 - d * 2, y + i * 2, 4, 2, Foam);
                    break;
                case ShipSlot.Hull:
                    Box(x - 12 + d, y + i, 24 - d * 2, 2, i == -5 ? Brass : Foam);
                    break;
                case ShipSlot.Rigging:
                    Box(x - 6, y + 2 * i, 8 + i, 2, Foam);
                    Box(x - 9, y + 2 * i, 2, 2, Brass);
                    break;
                case ShipSlot.Navigation:
                    Box(x + 2 * i, y + 2 * (5 - d), 3, 3, Foam);
                    Box(x + 2 * i, y - 2 * (5 - d), 3, 3, Foam);
                    Box(x + i, y - i * 2, 3, 3, Brass);
                    break;
            }
        }
    }

    private static void DrawMods(Player player)
    {
        Preview(410, 343);
        foreach (ShipSlot slot in ShipModRegistry.Slots)
        {
            int x = (int)slot < 2 ? 32 : 564, y = 181 + (int)slot % 2 * 88;
            var part = ShipModRegistry.Active(slot);
            string status = part != null ? Lang.GetItemNameValue(part.ItemType) :
                Text(ShipModRegistry.Key(slot) == "" ? "Vacant" : "Unknown");
            Box(x, y, 224, 76, selected == slot ? Brass : Slate);
            Box(x + 2, y + 2, 220, 72, selected == slot ? Teal : Ink);
            Badge(x + 28, y + 37, slot);
            Caption(Text(slot.ToString()), x + 132, y + 22, 175, Brass);
            Caption(status, x + 132, y + 52, 175, Foam);
            if (Click(Area(x, y, 224, 76)))
            {
                selected = slot;
                candidate = 0;
            }
        }
        var installed = ShipModRegistry.Active(selected);
        bool empty = ShipModRegistry.Key(selected) == "";
        List<int> options = [];
        for (int i = 0; empty && i < 50; i++)
            if (!player.inventory[i].IsAir && ShipModRegistry.Match(selected, player.inventory[i].type) != null)
                options.Add(i);
        if (options.Count > 1 && Pick(46, 390, 94, Text("Next")))
            candidate++;
        int index = options.Count > 0 ? options[candidate % options.Count] : -1;
        ShipMod partToShow = installed ?? (index < 0 ? null : ShipModRegistry.Match(selected, player.inventory[index].type));
        Caption(Text(Shipyard.Busy ? "Pending" : selected + "Info"), 410, 373, 740, Brass);
        Caption(partToShow != null ? Lang.GetItemNameValue(partToShow.ItemType) + "  ·  " +
            Language.GetTextValue(partToShow.EffectKey) : Text(empty ? "NoParts" : "Unknown"), 410, 408, 530, Foam);
        bool ready = Shipyard.Empty && HarborSystem.Built;
        if (Pick(196, 440, 208, Text("Install"), ready && index >= 0))
            HarborSystem.Request(HarborAction.Install, (byte)((int)selected * 50 + index));
        if (Pick(416, 440, 208, Text("Remove"), ready && installed != null))
            HarborSystem.Request(HarborAction.Remove, (byte)selected);
    }
}
