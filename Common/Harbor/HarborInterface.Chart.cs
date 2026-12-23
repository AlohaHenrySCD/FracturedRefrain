using System;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.Localization;

namespace FracturedRefrain.Common.Harbor;

public sealed partial class HarborInterface
{
    private static string Port(int region) => Text("Route" + region);
    private static Color Tint(int region) => region switch
    {
        SteelMap.Region => new(98, 229, 213),
        Grove.Region => new(172, 127, 221),
        2 => new(122, 201, 254),
        1 => new(243, 137, 86),
        _ => Foam
    };

    // Reserve the horizontal axis for the main passage. Other stops fill the two outer arcs.
    internal static Point Node(int region)
    {
        if (HarborSystem.HasSteel)
            return region switch
            {
                0 => new(112, 219), 1 => new(160, 122), 2 => new(255, 319),
                Grove.Region => new(398, 219), SteelMap.Region => new(350, 122),
                _ => throw new ArgumentOutOfRangeException(nameof(region))
            };
        int count = HarborMap.Regions;
        if (region == 0)
            return new(112, 219);
        if (region == Grove.Region)
            return new(398, 219);
        int i = region < Grove.Region ? region - 1 : region - 2;
        int stops = count - (count > Grove.Region ? 2 : 1);
        int rowCount = (stops + 1 - i % 2) / 2;
        return new(57 + 396 * (i / 2 + 1) / (rowCount + 1), i % 2 == 0 ? 122 : 319);
    }

    internal static Rectangle NodeBounds(int region)
    {
        Point node = Node(region);
        return new(node.X - 78, node.Y - 44, 156, 91);
    }

    private static void Compass(int x, int y, Color color)
    {
        for (int i = -10; i <= 10; i++)
        {
            int d = Math.Abs(i);
            Box(x + 2 * i, y - (10 - d) / 2, 2, 1 + 10 - d, color);
            Box(x - (10 - d) / 2, y + 2 * i, 1 + 10 - d, 2, color);
        }
        Box(x - 3, y - 3, 6, 6, Ink);
        Box(x - 1, y - 1, 2, 2, Foam);
    }

    private static void DrawChart(HarborPlayer visit)
    {
        if (!Panel(Text("Chart")))
            return;
        if (target >= HarborMap.Regions)
            target = 0;
        int here = visit.Region;
        float time = Main.GlobalTimeWrappedHourly;
        Box(26, 73, 462, 326, Slate);
        Box(28, 75, 458, 322, Ink);
        for (int i = 0; i < 14; i++)
            Box(28, 75 + i * 23, 458, 23, Color.Lerp(Ink, Teal, .45f * i / 14));
        for (int x = 49; x < 486; x += 42)
            Box(x, 75, 1, 322, Teal * .52f);
        for (int y = 96; y < 397; y += 42)
            Box(28, y, 458, 1, Teal * .52f);
        for (int i = 0; i < 98; i++)
            Box(31 + i * 127 % 447, 82 + i * i * 37 % 311, 2, 2, Foam * (.4f + .27f * MathF.Sin(i + time)));
        Compass(67, 114, Brass);
        for (int i = 0; i < HarborMap.Regions; i++)
            for (int j = i + 1; j < HarborMap.Regions; j++)
            {
                if (!HarborShip.CanSail(i, j))
                    continue;
                bool chosen = i == here && j == target || i == target && j == here;
                bool main = i == 0 && j == Grove.Region;
                Point a = Node(i), b = Node(j);
                int n = (int)(a.ToVector2() - b.ToVector2()).Length() / 11;
                for (int k = 0; k < n; k++)
                {
                    float t = (k + (chosen ? (time * 2 % 1) : 0)) / n;
                    if (chosen && j == here)
                        t = 1 - t;
                    Vector2 p = Vector2.Lerp(a.ToVector2(), b.ToVector2(), t);
                    Box((int)p.X, (int)p.Y, main || chosen ? 6 : 3, chosen ? 4 : 2,
                        chosen ? Brass : main ? Foam : Muted * .45f);
                }
            }
        for (int i = 0; i < HarborMap.Regions; i++)
        {
            Point node = Node(i);
            int x = node.X, y = node.Y;
            Rectangle bounds = NodeBounds(i);
            Rectangle hit = Area(bounds.X, bounds.Y, bounds.Width, bounds.Height);
            bool hover = hit.Contains(Main.mouseX, Main.mouseY);
            if (Click(hit))
                target = i;
            Color accent = target == i ? Brass : hover ? Foam : Tint(i);
            if (target == i || hover)
                for (int j = 0; j < 40; j++)
                {
                    float a = j * MathHelper.TwoPi / 40 + time * .2f;
                    Box(x + (int)(40 * MathF.Cos(a)), y - 5 + (int)(32 * MathF.Sin(a)), 3, 3, accent);
                }
            Silhouette(i, x, y, Tint(i));
            if (HarborSystem.Built && HarborShip.Docked && HarborShip.Region == i)
            {
                Box(x + 27, y - 31, 2, 28, Brass);
                Box(x + 29, y - 31, 14, 9, Brass);
            }
            Box(x - 78, y + 18, 156, 29, Ink);
            Caption(Port(i), x, y + 33, 155, accent);
        }
        Caption(Port(target), 648, 90, 298, Tint(target));
        string info = target == Grove.Region ? Language.GetTextValue("Mods.FracturedRefrain.ShamanGrove.PortInfo") :
            Text("PortInfo" + target);
        Caption(info, 648, 122, 304, Muted);
        bool denied = target == SteelMap.Region && !HarborShip.CanTravel(visit.Player, target);
        Caption(denied ? Language.GetTextValue("Mods.FracturedRefrain.SteelShudder.Denied") :
            Text(target == SteelMap.Region ? "SteelLaw" : target == here ? "Here" : "Open"),
            648, 150, 300, denied ? Color.OrangeRed : Brass);
        Box(511, 174, 278, 2, Slate);
        Caption(HarborSystem.Built ? Style : Text("NoShip"), 648, 198, 300, Foam);
        Caption(Core, 648, 225, 300, Muted);
        Caption(Condition, 648, 252, 300, Muted);
        Box(511, 273, 278, 2, Slate);
        Caption(Text("Crew"), 648, 296, 300, Brass);
        int row = 323;
        foreach (Player member in Main.ActivePlayers)
        {
            var crew = member.GetModPlayer<HarborPlayer>();
            string state = !crew.Sailing ? "Ashore" : member.whoAmI == HarborShip.Pilot ? "Pilot" : "Aboard";
            Caption(member.name + "   ·   " + Text(state), 648, row, 300, crew.Sailing ? Foam : Muted);
            if ((row += 26) > 383)
                break;
        }
        bool present = HarborShip.Docked && HarborShip.Region == here;
        string status = !HarborSystem.Built ? "NeedHull" : !HarborSystem.Core ? "NeedCore" :
            !HarborShip.Docked ? "Underway" : "Moored";
        Caption(status == "Moored" ? Format(status, Port(HarborShip.Region)) : Text(status), 410, 415, 765, Brass);
        if (Pick(28, 440, 240, Text(visit.Sailing ? "Land" : "Board"),
            visit.Sailing || present && HarborSystem.Built && HarborSystem.Core))
            HarborSystem.Request(visit.Sailing ? HarborAction.Land : HarborAction.Board);
        bool captain = visit.Sailing && visit.Player.whoAmI == HarborShip.Pilot;
        if (Pick(282, 440, 256, Text("Sail"), captain && present && HarborShip.CanSail(here, target) &&
            HarborShip.CanTravel(visit.Player, target), true))
            HarborSystem.Request(HarborAction.Course, (byte)target);
        if (here != 0 && Pick(552, 440, 240, Text("Ferry"), !visit.Sailing))
        {
            chartOpen = false;
            HarborSystem.Request(HarborAction.Ferry);
        }
    }

    private static void Silhouette(int port, int x, int y, Color color)
    {
        Box(x - 31, y + 5, 62, 3, color);
        Box(x - 21, y + 10, 42, 2, color * .5f);
        for (int i = -1; i <= 1; i++)
        {
            int at = x + i * 16;
            int h = i == 0 ? 32 : i == 1 ? 18 : 23;
            switch (port)
            {
                case 0:
                    Box(at - 6, y - h + 6, 12, h, color);
                    Box(at - 8, y - h + 4, 16, 3, Brass);
                    Box(at - 2, y - h + 11, 4, 6, Ink);
                    break;
                case 1:
                    Box(at - 4, y - 15, 8, 20, color);
                    Box(at - 6, y - 18, 12, 4, color);
                    if (i != 1)
                        Box(at, y - 21, 16, 5, color);
                    break;
                case SteelMap.Region:
                    Box(at - 7, y - h + 5, 14, h, color);
                    Box(at - 5, y - h + 2, 9, 4, Foam);
                    if (i == 0)
                        Box(at, y - h - 6, 1, 9, Brass);
                    for (int j = 8; j < h; j += 5)
                        Box(at - 5, y - h + j, 10, 2, Ink);
                    break;
                case Grove.Region:
                    Box(at - 2, y - h + 10, 4, h - 4, color);
                    Box(at - 9, y - h + 4, 18, 12, color);
                    Box(at - 5, y - h, 10, 6, color);
                    Box(at + 3, y - h + 10, 3, 3, Foam);
                    break;
                default:
                    for (int j = 0; j < h; j += 2)
                        Box(at - j / 3, y + 6 - h + j, 2 + 2 * (j / 3), 2, color);
                    break;
            }
        }
    }

    private static bool Crossing => Main.netMode != NetmodeID.Server && !Main.gameMenu && HarborMap.Active &&
        HarborShip.Stage == VoyageStage.Crossing && Main.LocalPlayer.GetModPlayer<HarborPlayer>().Sailing;

    public override void Load() => On_ScreenDarkness.DrawFront += HiddenCrossing;
    public override void Unload() => On_ScreenDarkness.DrawFront -= HiddenCrossing;

    // Vanilla skips all interface layers with F11. Keep the midpoint covered there too.
    private static void HiddenCrossing(On_ScreenDarkness.orig_DrawFront orig, SpriteBatch batch)
    {
        orig(batch);
        if (Main.hideUI && Crossing)
            DrawCrossing();
    }

    public override void ModifyScreenPosition()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !HarborMap.Active ||
            !Main.LocalPlayer.GetModPlayer<HarborPlayer>().Sailing)
            return;
        // Ease the view ahead of the bow as the sails fill and back to the deck at the quay.
        Main.screenPosition.X += HarborShip.Heading * HarborShip.Thrust * 56;
    }

    private int lastVoyage;
    private VoyageStage lastStage;
    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !HarborMap.Active ||
            !Main.LocalPlayer.GetModPlayer<HarborPlayer>().Sailing)
            return;
        if (!HarborShip.Docked)
            Main.mapFullscreen = false;
        if (HarborShip.Voyage != lastVoyage || HarborShip.Stage != lastStage)
        {
            lastVoyage = HarborShip.Voyage;
            lastStage = HarborShip.Stage;
            if (!HarborShip.Docked)
                SoundEngine.PlaySound(lastStage == VoyageStage.Crossing ? SoundID.Item29 : SoundID.Splash);
        }
    }

    private static bool DrawCrossing()
    {
        if (!Crossing)
            return true;
        float frame = HarborShip.VisualFrame, t = frame / 180;
        float opacity = MathHelper.SmoothStep(0, 1, Math.Min(frame, 180 - frame) / 18);
        Color dusk = Color.Lerp(new(29, 74, 138), Tint(HarborShip.To), MathHelper.SmoothStep(0, .7f, t));
        int w = Main.screenWidth, h = Main.screenHeight, sea = h * 3 / 5;
        int ship = (int)(w * (.32f + .36f * t)), water = sea + (int)(5 * MathF.Sin(frame * .13f));
        for (int i = 0; i < 64; i++)
        {
            float light = 1 - Math.Abs(i / 64f - .6f) * 1.65f;
            Fill(new(0, h * i / 64, w, h / 64 + 1), Color.Lerp(new(7, 11, 37), dusk, light * light) * opacity);
        }
        for (int i = 0; i < 128; i++)
        {
            float a = i * .1f + frame * .026f;
            int y = (int)(h * (.22f + .07f * Math.Sin(a) + .045f * Math.Cos(2.3f * a)));
            for (int j = 0; j < 5; j++)
                Fill(new(w * i / 128, y - j * h / 40, w / 128 + 1, h / 40 + 1),
                    Color.Lerp(Foam, dusk, t) * ((5 - j) * .041f * opacity));
            int x = (int)((i * 197 + 5000 - frame * (1 + i % 4)) % w);
            Fill(new(x, i * 59 % sea, 2 + i % 3, 2), Foam * opacity);
            Fill(new(x, sea + i * 53 % (h - sea), i % 24 + 6, 2), Foam * (.45f * opacity));
        }
        for (int i = 0; i < 160; i++)
        {
            float wave = MathF.Sin(i * .34f + frame * .09f) + MathF.Cos(i * .13f + frame * .07f);
            int crest = sea + (int)(wave * 5);
            Fill(new(w * i / 160, crest, w / 160 + 1, 12), dusk * (.58f * opacity));
            Fill(new(w * i / 160, crest, w / 160 + 1, 2), Foam * (.55f * opacity));
        }
        Color silhouette = new Color(6, 16, 36) * opacity;
        HarborView.DrawShip(ship, water, frame / 60, new(HarborSystem.Hull, HarborSystem.Sail, 0, 1, 1),
            (x, y, width, height, c) => Fill(new(x, y, width, height), silhouette),
            (x, y, a, b, c, width) => Utils.DrawLine(Main.spriteBatch, new Vector2(x, y) + Main.screenPosition,
                new Vector2(a, b) + Main.screenPosition, silhouette, silhouette, width),
            (x, y, c) => Fill(new(x - 2, y - 2, 5, 5), Brass * opacity), wake: false);
        for (int i = 0; i < 48; i++)
        {
            float wave = (i * .31f + frame * .05f) % 1;
            Fill(new(ship - 80 - (int)(wave * 140), water - (int)(MathF.Sin(wave * MathHelper.Pi) * (i % 26)),
                8, 3), Foam * ((1 - wave) * opacity));
        }
        int bar = Math.Min(600, w - 90), start = (w - bar) / 2, bottom = h * 4 / 5;
        Fill(new(start - 16, bottom - 12, bar + 32, 66), Ink * (.88f * opacity));
        Fill(new(start, bottom, bar, 4), Slate * opacity);
        Fill(new(start, bottom, (int)(bar * t), 4), Brass * opacity);
        Fill(new(start + (int)(bar * t) - 4, bottom - 3, 9, 10), Foam * opacity);
        Label(Port(HarborShip.From), w / 2 - bar / 4, bottom + 33, Brass * opacity, bar / 2 - 36);
        Label(Port(HarborShip.To), w / 2 + bar / 4, bottom + 33, Brass * opacity, bar / 2 - 36);
        Fill(new(w / 2 - 23, bottom + 32, 43, 2), Brass * opacity);
        for (int i = 0; i < 7; i++)
            Fill(new(w / 2 + 8 + 2 * i, bottom + 26 + i, 2, 14 - 2 * i), Brass * opacity);
        return true;
    }
}
