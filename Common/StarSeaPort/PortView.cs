using System.Collections.Generic;
using FracturedRefrain.Content.Tiles.StarSeaPort;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using static FracturedRefrain.Common.StarSeaPort.StarSeaPortProtoWorldSystem;

namespace FracturedRefrain.Common.StarSeaPort;

[Autoload(Side = ModSide.Client)]
public sealed class PortView : ModSystem
{
    private Asset<Texture2D> facade;

    public override void Load() =>
        facade = ModContent.Request<Texture2D>("FracturedRefrain/Assets/StarSeaPort/BuildingAFacadeMask");

    private static bool AtDoor(Point p, int x, int y) =>
        Main.tile[x, y].HasTile && Main.tile[x, y].TileType == ModContent.TileType<PortDoorOpen>()
        && System.Math.Abs(p.X - x) <= 2 && p.Y >= y - 1 && p.Y <= y + 2;

    public override void PostUpdatePlayers()
    {
        Point p = Main.LocalPlayer.Center.ToTileCoordinates();
        foreach (PortSite site in Sites)
        {
            if (site.IsHill)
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
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || Sites.Count == 0 || !facade.IsLoaded)
            return;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        foreach (PortSite site in Sites)
        {
            if (site.IsHill || site.Opacity <= 0 || !Standing(site.Shop))
                continue;
            DrawFloor(site, site.Lower);
            DrawFloor(site, site.Upper);
        }
        batch.End();
    }

    private void DrawFloor(PortSite site, Rectangle room)
    {
        for (int x = room.Left; x < room.Right; x++)
            for (int y = room.Top; y < room.Bottom; y++)
            {
                Vector2 pos = new(x * 16 - (int)Main.screenPosition.X, y * 16 - (int)Main.screenPosition.Y);
                if (pos.X < -32 || pos.Y < -32 || pos.X > Main.screenWidth + 16 || pos.Y > Main.screenHeight + 16)
                    continue;
                Rectangle src = new((x - site.Lower.X) * 16, (y - site.Upper.Y) * 16, 16, 16);
                Color tint = Lighting.GetColor(x, y);
                // Retain a little candlelight in the glazed bays at night.
                int column = x - site.Shop.X;
                if (y - room.Top is >= 2 and <= 5 &&
                    (column is >= 25 and <= 27 or >= 32 and <= 34 or >= 39 and <= 41
                        || room == site.Lower && column is 18 or 47))
                    tint = Color.Lerp(tint, Color.White, 0.16f);
                Main.spriteBatch.Draw(facade.Value, pos, src, tint * site.Opacity);
            }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Sites.Count == 0 || Main.netMode == NetmodeID.Server)
            return;
        layers.Insert(0, new LegacyGameInterfaceLayer("FracturedRefrain: Port interior", DrawCurtain, InterfaceScaleType.Game));
    }

    private static bool DrawCurtain()
    {
        Point center = Main.LocalPlayer.Center.ToTileCoordinates();
        int w = Main.screenWidth, h = Main.screenHeight;
        void Fill(int left, int top, int right, int bottom, Color color)
        {
            if (right > left && bottom > top)
                Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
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
        return true;
    }
}
