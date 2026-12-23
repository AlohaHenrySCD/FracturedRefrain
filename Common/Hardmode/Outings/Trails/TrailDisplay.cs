using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class TrailDisplay : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || Main.mapFullscreen || Main.playerInventory ||
            Main.LocalPlayer.dead || Main.LocalPlayer.HeldItem.ModItem is not RouteCard) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Outing route", Draw, InterfaceScaleType.UI));
    }

    private static string Text(string key, params object[] args) =>
        Language.GetTextValue(TrailRoutes.Prefix + key, args);

    private static string Step(Point delta) =>
        Text(delta.X >= 0 ? "East" : "West", Math.Abs(delta.X)) + "  " +
        Text(delta.Y >= 0 ? "Down" : "Up", Math.Abs(delta.Y));

    private static bool Draw()
    {
        Player player = Main.LocalPlayer;
        TrailRun run = TrailRoutes.LocalRun(player);
        var batch = Main.spriteBatch;
        Vector2 screen = new Vector2(Main.screenWidth, Main.screenHeight) / Main.UIScale;
        Vector2 basePos = new(screen.X * .5f, screen.Y - 95);
        void Line(string text, int dy, Color color)
        {
            float w = FontAssets.MouseText.Value.MeasureString(text).X;
            Utils.DrawBorderString(batch, text, basePos + Vector2.UnitY * dy, color,
                Math.Min(.88f, (screen.X - 28) / Math.Max(1, w)), .5f, .5f);
        }

        if (run == null)
        {
            Line(Text(Main.hardMode && ShatteredFirmamentSystem.InMainWorld ? "Start" : "Locked"), 0, Color.Wheat);
            return true;
        }

        int hover = RouteCard.Hover(run);
        var icons = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Outings/Trails/TrailIcons",
            AssetRequestMode.ImmediateLoad).Value;
        for (int i = 0; i < run.Count; i++)
        {
            int icon = run.Route switch
            {
                0 => i < 3 ? 0 : 1, // compass or sand
                1 => 2,             // footprint
                _ => i < 2 ? 3 : 4  // vine or basket
            };
            Vector2 pos = Vector2.Transform(run.Position(i) - Main.screenPosition,
                Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
            Vector2 edge = Vector2.Clamp(pos, new Vector2(22, 72), screen - new Vector2(22, 50));
            bool visible = pos == edge;
            int size = !visible ? 13 : i == hover ? 30 : 22;
            bool done = run.Route switch
            {
                0 => i < 3 && run.Measured(i),
                1 => i < run.Progress - 1,
                _ => i == 0 ? run.Left == 4 : i == 1 ? run.Right == 4 : run.Progress == 25
            };
            Color tint = hover == i ? Color.Goldenrod : done ? Color.Teal : Color.DarkSlateGray;
            Utils.DrawInvBG(batch, Utils.CenteredRectangle(edge, new Vector2(size + 10)), tint);
            batch.Draw(icons, edge, icons.Frame(5, 1, icon), Color.White, 0,
                new Vector2(16), size / 32f, SpriteEffects.None, 0);
            if (!visible) continue;
            string label = run.Route switch
            {
                0 when i < 3 => (i + 1).ToString(),
                1 when i == 0 => Text("First"),
                2 when i < 2 => $"{(i == 0 ? run.Left : run.Right)}/4",
                _ => ""
            };
            if (label.Length > 0)
                Utils.DrawBorderString(batch, label, edge - Vector2.UnitY * 26, Color.Wheat, .82f, .5f, .5f);
        }

        if (run.Route == 0)
        {
            string Read(int i) => run.Measured(i) ? run.Readings[i].ToString() : "?";
            Line(Text("Range", Read(0), Read(1), Read(2)), 0, Color.Wheat);
            Line(hover >= 3 ? Text("Compare", run.Range(0, hover), run.Range(1, hover), run.Range(2, hover)) :
                Text(run.Progress == 8 ? "Find" : "Measure"), 23, Color.LightBlue);
        }
        else if (run.Route == 1)
        {
            int last = run.Progress - 2;
            Line(last < 0 ? Text("BeginIce") :
                Text("Track", last + 1, Step(run.Points[last + 1] - run.Points[last])), 0, Color.Wheat);
            Line(last >= 0 && hover >= 0 ? Text("Stride", Step(run.Points[hover] - run.Points[last])) :
                Text("Stand"), 23, Color.LightBlue);
        }
        else
        {
            Line(Text("Level", run.Left, run.Right), 0, Color.Wheat);
            string hint = run.Progress == 25 ? "Collect" : hover is not (0 or 1) ? "Lift" :
                player.WithinRange(run.Position(hover), TrailRun.ShortPull) ? "Short" :
                player.WithinRange(run.Position(hover), 96) ? "Long" : "Closer";
            Line(Text(hint), 23, Color.LightBlue);
        }
        return true;
    }
}
