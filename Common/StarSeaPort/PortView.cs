using System.Collections.Generic;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.StarSeaPort.PortRegistry;

namespace FracturedRefrain.Common.StarSeaPort;

[Autoload(Side = ModSide.Client)]
public sealed class PortView : ModSystem
{
    // A facade shares one local fade across its panels. Only interior cells
    // are painted. Doorways, structural slabs and open galleries stay native.
    private sealed class Panel(string name, Rectangle room, Point origin, int roofType, int axis,
        params (int Left, int Right)[] windows)
    {
        private readonly Asset<Texture2D> texture = ModContent.Request<Texture2D>(
            $"FracturedRefrain/Assets/StarSeaPort/{name}FacadeMask");
        internal readonly Rectangle Room = room;

        internal bool Standing()
        {
            static bool Is(int x, int y, int type)
            {
                Tile tile = Main.tile[x, y];
                return tile.HasUnactuatedTile && tile.TileType == type;
            }

            int stone = ModContent.TileType<PortLimestoneBlock>();
            return Is(Room.Left - 1, Room.Top, stone) && Is(Room.Right, Room.Top, stone)
                && Is(axis, Room.Top - 1, roofType) && WorldGen.SolidTile(axis, Room.Bottom);
        }

        internal void Draw(float opacity, Rectangle visible)
        {
            if (!texture.IsLoaded)
                return;
            Rectangle area = Rectangle.Intersect(Room, visible);
            for (int x = area.Left; x < area.Right; x++)
            for (int y = area.Top; y < area.Bottom; y++)
            {
                Vector2 pos = new(x * 16 - (int)Main.screenPosition.X, y * 16 - (int)Main.screenPosition.Y);
                Rectangle src = new((x - origin.X) * 16, (y - origin.Y) * 16, 16, 16);
                Color tint = Lighting.GetColor(x, y);
                if (y >= Room.Top + 2 && y < Room.Bottom - 2)
                    foreach (var window in windows)
                        if (x - Room.Left >= window.Left && x - Room.Left <= window.Right)
                        {
                            tint = Color.Lerp(tint, Color.White, 0.16f);
                            break;
                        }
                Main.spriteBatch.Draw(texture.Value, pos, src, tint * opacity);
            }
        }
    }

    private sealed class Facade(Panel[] panels, Point[] doors, bool tower = false)
    {
        private int opacity = 14;

        internal void Update(Point p)
        {
            bool inside = false;
            foreach (Panel panel in panels)
            {
                Rectangle r = panel.Room;
                if (tower)
                    r.Height++; // Stair openings between two floors.
                inside |= r.Contains(p);
            }
            foreach (Point door in doors)
                if (System.Math.Abs(p.X - door.X) <= 2 && p.Y >= door.Y - 1 && p.Y <= door.Y + 2 &&
                    Main.tile[door.X, door.Y].HasTile && Main.tile[door.X, door.Y].TileType == ModContent.TileType<PortDoorOpen>())
                    inside = true;
            opacity = System.Math.Clamp(opacity + (inside ? -1 : 1), 0, 14);
        }

        internal void Draw(Rectangle visible)
        {
            if (opacity == 0)
                return;
            bool onScreen = false;
            foreach (Panel panel in panels)
                onScreen |= visible.Intersects(panel.Room);
            if (!onScreen)
                return;
            foreach (Panel panel in panels)
                if (!panel.Standing())
                    return;
            foreach (Panel panel in panels)
                panel.Draw(opacity / 14f, visible);
        }
    }

    private static bool showCanvas;
    private Facade[] town;
    private readonly Dictionary<Point, Facade> chandlers = new();

    private static Facade House(string name, int left, int right, int ceiling, int floor,
        params (int, int)[] windows)
    {
        Rectangle room = new(left + 1, FirmamentPort.Street + ceiling + 1, right - left - 1, floor - ceiling - 1);
        // The registry's centre lintel is gilded. Use a timber support outside it.
        int axis = name == "Registry" ? left + 4 : room.Center.X;
        Point door = new(left, room.Bottom - 3);
        return new([new(name, room, room.Location, ModContent.TileType<PortTimberBeamBlock>(), axis, windows)],
            name == "Tavern" ? [door] : [door, new(right, door.Y)]);
    }

    private static Facade Tower(string side, int center, int count, int rise, int radius)
    {
        var panels = new Panel[count];
        int bottom = FirmamentPort.Street - 36;
        for (int i = 0; i < count; i++)
        {
            int r = radius - i;
            Rectangle room = new(center - r + 1, bottom - (i + 1) * rise + 1, 2 * r - 1, rise - 1);
            (int, int)[] windows = i == 0
                ? side == "East" ? [(1, 3)] : [(1, 3), (room.Width - 4, room.Width - 2)]
                : [(1, 3), (r - 2, r), (room.Width - 4, room.Width - 2)];
            panels[i] = new(side + "Tower" + (i + 1), room, room.Location,
                ModContent.TileType<PortCorniceTrimBlock>(), room.Left + 2, windows);
        }
        return new(panels, [new(center - radius, bottom - 3), new(center + radius, bottom - 3)], tower: true);
    }

    private Facade Chandler(PortSite site)
    {
        if (chandlers.TryGetValue(site.Shop, out Facade facade))
            return facade;
        var origin = new Point(site.Lower.X, site.Upper.Y);
        int x = site.Shop.X, y = site.Shop.Y;
        return chandlers[site.Shop] = new(
        [
            new("BuildingA", site.Lower, origin, ModContent.TileType<PortTimberBeamBlock>(), x + 33,
                (3, 3), (10, 12), (17, 19), (24, 26), (32, 32)),
            new("BuildingA", site.Upper, origin, ModContent.TileType<PortCorniceTrimBlock>(), x + 33,
                (3, 5), (10, 12), (17, 19))
        ], [new(x + 14, y + 24), new(x + 50, y + 24), new(x + 21, y + 15), new(x + 45, y + 15)]);
    }

    public override void OnWorldLoad()
    {
        showCanvas = false;
        chandlers.Clear();
        town =
        [
            House("Crew", 1190, 1212, -9, 0, (2, 6), (12, 17)),
            House("Captain", 1194, 1210, -18, -9, (2, 4), (8, 12)),
            House("Flowers", 1283, 1299, -20, -11, (2, 5), (9, 11)),
            House("Bakery", 1316, 1342, -11, 0, (2, 5), (10, 13), (19, 21)),
            House("Observatory", 1322, 1350, -34, -22, (2, 4), (7, 9), (12, 14), (17, 19), (22, 24)),
            House("Masonry", 1360, 1390, -11, 0, (2, 5), (12, 15), (23, 26)),
            House("MasonLoft", 1375, 1390, -22, -11, (2, 5)),
            House("Tavern", 1456, 1474, -18, -9, (2, 4), (12, 14)),
            House("Compass", 1512, 1545, -12, 0, (3, 7), (11, 13), (21, 27)),
            House("Registry", 1567, 1587, -12, 0, (2, 4), (14, 16)),
            House("Office", 1633, 1660, -12, 0, (3, 7), (18, 21)),
            House("Navigator", 1546, 1573, -24, -12, (3, 5), (10, 15), (19, 22)),
            House("Keeper", 1632, 1658, -24, -12, (3, 7), (15, 20)),
            Tower("West", 1560, 4, 11, 12),
            Tower("East", 1632, 3, 10, 14),
            House("TeaGallery", 1711, 1727, -23, -12, (2, 5), (9, 12)),
            House("Yard", 1920, 1951, -11, 0, (3, 8), (19, 25)),
            House("SailLoft", 1927, 1947, -22, -11, (2, 6), (12, 15))
        ];
    }

    public override void Load()
    {
        On_Main.DrawBlack += DrawBlack;
        On_ScreenDarkness.DrawFront += DrawFront;
    }

    public override void Unload()
    {
        On_ScreenDarkness.DrawFront -= DrawFront;
        On_Main.DrawBlack -= DrawBlack;
    }

    private static void DrawBlack(On_Main.orig_DrawBlack orig, Main main, bool force) =>
        orig(main, force || Systems.ShatteredFirmamentSystem.InFirmament);

    public override void PostUpdatePlayers()
    {
        Point p = Main.LocalPlayer.Center.ToTileCoordinates();
        if (!ShipyardUpgradeRegistry.AtYard(p))
            showCanvas = false;
        if (FirmamentPort.Active)
            foreach (Facade facade in town)
                facade.Update(p);
        foreach (PortSite site in Sites)
            if (site.HasFacade)
                Chandler(site).Update(p);
    }

    public override void PostDrawTiles()
    {
        if (Main.gameMenu || !PortRegistry.Any)
            return;
        Rectangle visible = new((int)Main.screenPosition.X / 16 - 2, (int)Main.screenPosition.Y / 16 - 2,
            Main.screenWidth / 16 + 5, Main.screenHeight / 16 + 5);
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        foreach (PortSite site in Sites)
            if (site.HasFacade)
                Chandler(site).Draw(visible);
        if (FirmamentPort.Active)
            foreach (Facade facade in town)
                facade.Draw(visible);
        if (showCanvas && ShipyardUpgradeRegistry.AtYard(Main.LocalPlayer.Center.ToTileCoordinates()))
            DrawCanvas(batch);
        batch.End();
    }

    internal static string ToggleCanvas()
    {
        if (!ShipyardUpgradeRegistry.AtYard(Main.LocalPlayer.Center.ToTileCoordinates()))
            return PortResident.Text("YardOnly");
        showCanvas = !showCanvas;
        return PortResident.Text(showCanvas ? "CanvasOn" : "CanvasOff");
    }

    private static void DrawCanvas(SpriteBatch batch)
    {
        Rectangle area = ShipyardCanvas.Bounds;
        int left = area.Left * 16 - (int)Main.screenPosition.X;
        int top = area.Top * 16 - (int)Main.screenPosition.Y;
        int width = area.Width * 16, height = area.Height * 16;
        Color line = new Color(138, 238, 225) * .72f, gold = new Color(255, 221, 139) * .95f;
        void Bar(int x, int y, int w, int h, Color color) =>
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(left + x, top + y, w, h),
                new Rectangle(0, 0, 1, 1), color);

        for (int side = 0; side < 2; side++)
        {
            int x = side * width, y = side * height;
            Bar(x - 1, 0, 2, height, line);
            Bar(0, y - 1, width, 2, line);
            for (int i = 80; i < width; i += 80)
                Bar(i - 1, y - side * 8, 2, 8, gold);
            for (int i = 80; i < height; i += 80)
                Bar(x - side * 8, i - 1, 8, 2, gold);
            for (int end = 0; end < 2; end++)
            {
                Bar(end * (width - 24), y - 2, 24, 4, gold);
                Bar(x - 2, end * (height - 24), 4, 24, gold);
            }
        }
    }

    private static void DrawFront(On_ScreenDarkness.orig_DrawFront orig, SpriteBatch batch)
    {
        orig(batch);
        if (Main.gameMenu || !PortRegistry.Any)
            return;
        DrawCurtain(batch);
    }

    private static void DrawCurtain(SpriteBatch batch)
    {
        Point center = Main.LocalPlayer.Center.ToTileCoordinates();
        int w = Main.screenWidth, h = Main.screenHeight;
        void Fill(int left, int top, int right, int bottom, Color color)
        {
            if (right > left && bottom > top)
                batch.Draw(TextureAssets.MagicPixel.Value,
                    new Rectangle(left, top, right - left, bottom - top), new Rectangle(0, 0, 1, 1), color);
        }
        foreach (PortSite site in Sites)
        {
            Rectangle r = site.Inside;
            if (!r.Contains(center))
                continue;
            int x = r.X * 16 - (int)Main.screenPosition.X, y = r.Y * 16 - (int)Main.screenPosition.Y;
            int right = x + r.Width * 16, bottom = y + r.Height * 16;
            Color dark = new(30, 22, 31);
            Fill(-w, -h, w * 2, y, dark);
            Fill(-w, bottom, w * 2, h * 2, dark);
            Fill(-w, y, x, bottom, dark);
            Fill(right, y, w * 2, bottom, dark);
            break;
        }
        float fade = Main.LocalPlayer.GetModPlayer<PortPassage>().Blackout;
        if (fade > 0)
            Fill(-w, -h, w * 2, h * 2, Color.Black * fade);
    }
}
