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
    private Asset<Texture2D> facade;
    private ShopFront[] shops;

    private sealed class ShopFront(string name, int x, int y, int width)
    {
        internal readonly Asset<Texture2D> Texture = ModContent.Request<Texture2D>(
            $"FracturedRefrain/Assets/StarSeaPort/{name}FacadeMask");
        internal readonly Rectangle Room = new(x, FirmamentPort.Street + y, width, 10);
        internal float Opacity = 1f;

        internal bool Intact()
        {
            int stone = ModContent.TileType<PortLimestoneBlock>();
            int beam = ModContent.TileType<PortTimberBeamBlock>();
            bool Has(int i, int j, int type)
            {
                Tile tile = Main.tile[i, j];
                return tile.HasUnactuatedTile && tile.TileType == type;
            }
            return Has(Room.Left - 1, Room.Top, stone) && Has(Room.Right, Room.Top, stone)
                && Has(Room.Center.X, Room.Top - 1, beam)
                && WorldGen.SolidTile(Room.Center.X, Room.Bottom);
        }
    }

    public override void Load()
    {
        facade = ModContent.Request<Texture2D>("FracturedRefrain/Assets/StarSeaPort/BuildingAFacadeMask");
        shops = [new("Bakery", 1317, -10, 25), new("Masonry", 1361, -10, 29), new("TeaGallery", 1712, -22, 15)];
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

    public override void OnWorldLoad()
    {
        foreach (ShopFront shop in shops)
            shop.Opacity = 1f;
        foreach (PortSite site in FirmamentPort.Sites)
            site.Opacity = 1f;
    }

    private static bool AtDoor(Point p, int x, int y) =>
        Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ModContent.TileType<PortDoorOpen>()
        && System.Math.Abs(p.X - x) <= 2 && p.Y >= y - 1 && p.Y <= y + 2;

    public override void PostUpdatePlayers()
    {
        Point p = Main.LocalPlayer.Center.ToTileCoordinates();
        if (FirmamentPort.Active)
            foreach (ShopFront shop in shops)
            {
                Rectangle room = shop.Room;
                bool inside = room.Contains(p) || AtDoor(p, room.Left - 1, room.Bottom - 3) ||
                    AtDoor(p, room.Right, room.Bottom - 3);
                shop.Opacity = MathHelper.Clamp(shop.Opacity + (inside ? -1f : 1f) / 14f, 0, 1);
            }
        foreach (PortSite site in Sites)
        {
            if (!site.HasFacade)
                continue;
            int x = site.Shop.X, y = site.Shop.Y;
            bool inside = site.Lower.Contains(p) || site.Upper.Contains(p)
                || AtDoor(p, x + 14, y + 24) || AtDoor(p, x + 50, y + 24)
                || AtDoor(p, x + 21, y + 15) || AtDoor(p, x + 45, y + 15);
            site.Opacity = MathHelper.Clamp(site.Opacity + (inside ? -1f : 1f) / 14f, 0, 1);
        }
    }

    private static bool Standing(Point origin)
    {
        bool Anchor<T>(int x, int y) where T : ModTile
        {
            Tile tile = Main.tile[origin.X + x, origin.Y + y];
            return tile.HasUnactuatedTile && tile.TileType == ModContent.TileType<T>();
        }
        return Anchor<PortLimestoneBlock>(14, 19) && Anchor<PortLimestoneBlock>(50, 19)
            && Anchor<PortLimestoneBlock>(21, 10) && Anchor<PortLimestoneBlock>(45, 10)
            && Anchor<PortTimberBeamBlock>(33, 18) && Anchor<PortCorniceTrimBlock>(33, 9);
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !PortRegistry.Any || !facade.IsLoaded)
            return;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        foreach (PortSite site in Sites)
        {
            if (!site.HasFacade || site.Opacity <= 0 || !Standing(site.Shop))
                continue;
            Point origin = new(site.Lower.X, site.Upper.Y);
            DrawFloor(facade.Value, site.Lower, origin, site.Opacity, site);
            DrawFloor(facade.Value, site.Upper, origin, site.Opacity, site);
        }
        if (FirmamentPort.Active)
            foreach (ShopFront shop in shops)
                if (shop.Opacity > 0 && shop.Texture.IsLoaded && shop.Intact())
                    DrawFloor(shop.Texture.Value, shop.Room, shop.Room.Location, shop.Opacity);
        batch.End();
    }

    private static void DrawFloor(Texture2D texture, Rectangle room, Point origin, float opacity, PortSite site = null)
    {
        for (int x = room.Left; x < room.Right; x++)
            for (int y = room.Top; y < room.Bottom; y++)
            {
                Vector2 pos = new(x * 16 - (int)Main.screenPosition.X, y * 16 - (int)Main.screenPosition.Y);
                if (pos.X < -32 || pos.Y < -32 || pos.X > Main.screenWidth + 16 || pos.Y > Main.screenHeight + 16)
                    continue;
                Rectangle src = new((x - origin.X) * 16, (y - origin.Y) * 16, 16, 16);
                Color tint = Lighting.GetColor(x, y);
                // Retain a little candlelight in the glazed bays at night.
                int column = x - origin.X + 15;
                if (site != null && y - room.Top is >= 2 and <= 5 &&
                    (column is >= 25 and <= 27 or >= 32 and <= 34 or >= 39 and <= 41
                        || room == site.Lower && column is 18 or 47))
                    tint = Color.Lerp(tint, Color.White, 0.16f);
                Main.spriteBatch.Draw(texture, pos, src, tint * opacity);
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
