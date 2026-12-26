using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.CursedForest;

// Chapter subtitles pass input through. Only the return controls on the
// unfolded map take the pointer, without pausing the other traveller.
[Autoload(Side = ModSide.Client)]
public sealed partial class JourneyCard : ModSystem
{
    private const int Duration = 380;
    private static int remaining;
    private static bool? choiceLayer;
    private static string title, line;
    private static Color accent;
    private static Asset<Texture2D> ribbon;

    public override void Load()
    {
        const string art = "FracturedRefrain/Common/CursedForest/Journey/";
        ribbon = ModContent.Request<Texture2D>(art + "NightRibbon");
        route = ModContent.Request<Texture2D>(art + "TicketRoute");
        pins = ModContent.Request<Texture2D>(art + "TicketPins");
    }

    public override void Unload() => ribbon = route = pins = null;

    internal static void Show(string heading, string detail, Color ink, bool? choice = null)
    {
        if (Main.dedServ || Main.gameMenu || !ForestStory.Exploring)
            return;
        title = heading;
        line = detail;
        accent = ink;
        choiceLayer = choice;
        chartTicks = 0;
        remaining = Duration;
    }

    public override void ClearWorld()
    {
        remaining = chartTicks = 0;
        confirming = false;
    }
    public override void PostUpdateEverything()
    {
        if (chartTicks > 0)
        {
            if (!ForestStory.Exploring || Main.LocalPlayer.dead)
                chartTicks = 0;
            else if (Readable)
                --chartTicks;
        }
        if (remaining == 0)
            return;
        // Only the tree's decision can wait. The other cues follow live performances.
        if (!ForestStory.Exploring || Main.LocalPlayer.dead ||
            choiceLayer is bool cursed && (ForestWorld.Resolved || ForestWorld.Cursed != cursed))
            remaining = 0;
        else if (!choiceLayer.HasValue || Readable)
            remaining--;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if ((remaining <= 0 && chartTicks <= 0) || !ForestStory.Exploring)
            return;
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("FracturedRefrain: Forest journey", Draw, InterfaceScaleType.UI));
    }

    private static bool Readable => !Main.mapFullscreen && !Main.playerInventory &&
        Main.LocalPlayer.talkNPC < 0 && !Main.hideUI && ribbon.IsLoaded;

    private static bool Draw()
    {
        if (!Readable)
            return true;
        if (chartTicks > 0)
        {
            if (route.IsLoaded && pins.IsLoaded)
                Chart();
            return true;
        }
        float alpha = Math.Min(1, Math.Min(remaining / 35f, (Duration - remaining) / 16f));
        var font = FontAssets.MouseText.Value;
        float room = Math.Min(800, Main.screenWidth - 44);
        float scale = Math.Min(.96f, room / Math.Max(1, font.MeasureString(line).X));
        Vector2 at = new(Main.screenWidth * .5f, Math.Max(115, Main.screenHeight * .14f) - 6 * (1 - alpha));
        var art = ribbon.Value;
        Main.spriteBatch.Draw(art, at, null, Color.White * alpha, 0, art.Size() / 2f,
            new Vector2(Math.Min(1, (room + 60) / art.Width), 1), SpriteEffects.None, 0);
        Utils.DrawBorderString(Main.spriteBatch, title, at - Vector2.UnitY * 14, accent * alpha, 1.10f, .5f, .5f);
        Utils.DrawBorderString(Main.spriteBatch, line, at + Vector2.UnitY * 14, Color.FloralWhite * alpha, scale, .5f, .5f);
        return true;
    }
}
