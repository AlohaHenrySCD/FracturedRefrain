using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode;

// The display is a local instrument. World progress is granted only by
// Expedition.Handle or a wired SurveyRelay on the server.
[Autoload(Side = ModSide.Client)]
public sealed class InquiryOverlay : ModSystem
{
    private static bool Visible => Main.netMode != NetmodeID.Server && !Main.gameMenu && !Main.mapFullscreen &&
        !Main.hideUI && !Main.playerInventory && !Main.drawingPlayerChat && !Main.inFancyUI && !InquiryJournal.IsOpen &&
        Main.LocalPlayer is { active: true, dead: false, ghost: false, talkNPC: < 0 };

    private bool leftDown;

    public override void UpdateUI(GameTime gameTime)
    {
        bool click = Main.hasFocus && Main.mouseLeft && !leftDown;
        leftDown = Main.mouseLeft || !Main.hasFocus;
        if (Visible && Main.LocalPlayer.HeldItem.ModItem is UnfinishedPortrait)
            TicketOverlay.Update(Main.LocalPlayer, click);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!Visible) return;
        var held = Main.LocalPlayer.HeldItem.ModItem;
        if (held is not (UnfinishedPortrait or SurveyLens or SkyOptic or RepairProbe)) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (held is RepairProbe && Expedition.Has(Record.West | Record.East) && ShatteredFirmamentSystem.InMainWorld && index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Probe site", DrawSite, InterfaceScaleType.Game));
        if (index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Survey readout", Draw, InterfaceScaleType.UI));
    }

    private static bool DrawSite()
    {
        Vector2 start = new Vector2((Expedition.SiteX - 12) * 16, (Expedition.SiteY - 10) * 16) - Main.screenPosition;
        int x = (int)start.X, y = (int)start.Y;
        const int w = 25 * 16, h = 21 * 16;
        void Edge(int left, int top, int width, int height) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(left, top, width, height), Color.Aquamarine);
        Edge(x, y, w, 3);
        Edge(x, y + h - 3, w, 3);
        Edge(x, y, 3, h);
        Edge(x + w - 3, y, 3, h);
        return true;
    }

    private static bool Draw()
    {
        Player p = Main.LocalPlayer;
        if (!p.active || p.dead || p.ghost || p.talkNPC >= 0 || Main.drawingPlayerChat || Main.playerInventory || Main.inFancyUI ||
            !Main.hardMode || !ShatteredFirmamentSystem.InMainWorld) return true;
        // The UI layer has already converted the viewport to UI units.
        Vector2 screen = new(Main.screenWidth, Main.screenHeight);
        if (p.HeldItem.ModItem is UnfinishedPortrait)
        {
            TicketOverlay.Draw(p, screen);
            return true;
        }

        Vector2 at = new(screen.X / 2, screen.Y - 100);
        string Label(string key) => Language.GetTextValue(Expedition.Prefix + key);
        void Print(string value, Vector2 where, Color color)
        {
            float width = FontAssets.MouseText.Value.MeasureString(value).X;
            Utils.DrawBorderString(Main.spriteBatch, value, where, color,
                Math.Min(.88f, (screen.X - 24) / Math.Max(1, width)), .5f, .5f);
        }

        Point tile = p.Center.ToTileCoordinates();
        if (p.HeldItem.ModItem is not RepairProbe && p.ZoneBeach && Expedition.Has(Record.Engineer))
        {
            bool west = tile.X < Main.maxTilesX / 2;
            string shore = Label(west ? "Puzzle.West" : "Puzzle.East");
            Print(shore + "    " + Label("Station"), at, Color.Wheat);
            if (Expedition.Has(west ? Record.West : Record.East))
                Print(Language.GetTextValue(Expedition.Prefix + (west ? "West" : "East"),
                    west ? Expedition.SiteX : Expedition.SiteY), at + Vector2.UnitY * 24, Color.LightBlue);
            return true;
        }
        if (!Expedition.Has(Record.West | Record.East)) return true;
        Print($"X {tile.X} / {Expedition.SiteX}     Y {tile.Y} / {Expedition.SiteY}", at,
            Expedition.AtSeam(tile.X, tile.Y) ? Color.LightGreen : Color.Wheat);
        if (p.HeldItem.ModItem is SkyOptic && Expedition.Has(Record.Seam))
        {
            int tension = NPC.downedMoonlord ? 7 : NPC.LunarApocalypseIsUp ? 6 :
                NPC.downedGolemBoss ? 5 : NPC.downedPlantBoss ? 4 : 3;
            Color ink = tension >= 6 ? Color.Salmon : Color.LightBlue;
            Vector2 gauge = at + Vector2.UnitY * 48;
            int width = (int)Math.Min(224, screen.X - 40);
            Print($"{Label("Fissure")}   {tension} / 7", at + Vector2.UnitY * 24, ink);
            Utils.DrawInvBG(Main.spriteBatch, Utils.CenteredRectangle(gauge, new Vector2(width + 18, 20)),
                new Color(24, 34, 52, 232));
            for (int i = 0; i < 7; i++)
            {
                int left = (int)gauge.X - width / 2 + i * width / 7;
                Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                    new Rectangle(left, (int)gauge.Y - 4, width / 7 - 2, 8), i < tension ? ink : Color.DarkSlateGray);
            }
        }
        return true;
    }
}
