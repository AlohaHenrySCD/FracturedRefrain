using System;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed partial class FoundryWorld
{
    private static Point? requestedGate;
    private Point cursor;
    private Rectangle outline;
    private bool available;
    private ulong refresh;

    internal static void SelectGate(Point gate)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient) return;
        requestedGate = gate;
        Rectangle site = previews[Main.myPlayer].Site;
        if (site.X == gate.X && site.Y + FoundryPlan.Deck(site.Width) == gate.Y + 1) return;
        previews[Main.myPlayer] = default;
        ModContent.GetInstance<FoundryWorld>().refresh = 0;
    }

    internal static void LockSurvey(byte index, int x, int y)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || index >= sizes.Length || !Bounds.IsEmpty ||
            requestedGate != new Point(x, y)) return;
        requestedGate = null;
        Point size = sizes[index];
        Rectangle site = new(x, y + 1 - FoundryPlan.Deck(size.X), size.X, size.Y);
        if (!FitsWorld(site)) return;
        previews[Main.myPlayer] = (Main.LocalPlayer, site, Main.GameUpdateCount + 900);
        ModContent.GetInstance<FoundryWorld>().refresh = 0;
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || Main.mapFullscreen || !Bounds.IsEmpty ||
            !ShatteredFirmamentSystem.InMainWorld || Main.LocalPlayer.HeldItem.ModItem is not FoundryBlueprint)
            return;
        var preview = previews[Main.myPlayer];
        bool locked = preview.Owner == Main.LocalPlayer && Main.GameUpdateCount < preview.Until;
        Point aim = locked ? new Point(preview.Site.Left, preview.Site.Top + FoundryPlan.Deck(preview.Site.Width) - 1)
            : Main.MouseWorld.ToTileCoordinates();
        if (aim.Y < Main.UnderworldLayer) return;
        if (aim != cursor || Main.GameUpdateCount >= refresh)
        {
            cursor = aim;
            if (locked)
            {
                outline = preview.Site;
                available = ClearSite(outline, false);
            }
            else outline = Survey(aim.X, aim.Y, out available);
            refresh = Main.GameUpdateCount + 10;
        }
        if (outline.IsEmpty)
        {
            Point smallest = sizes[^1];
            outline = new Rectangle(aim.X, aim.Y + 1 - FoundryPlan.Deck(smallest.X), smallest.X, smallest.Y);
        }
        bool valid = available && Main.hardMode && Expedition.InReach(Main.LocalPlayer, aim.X, aim.Y);
        Color line = valid ? Color.Aquamarine : Color.OrangeRed;
        var batch = Main.spriteBatch;
        var pixel = TextureAssets.MagicPixel.Value;
        void Fill(int x, int y, int w, int h, Color tint) =>
            batch.Draw(pixel, new Rectangle(x - (int)Main.screenPosition.X, y - (int)Main.screenPosition.Y, w, h),
                new Rectangle(0, 0, 1, 1), tint);

        int left = outline.Left * 16, top = outline.Top * 16;
        int width = outline.Width * 16, height = outline.Height * 16;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            Fill(left, top, width, height, line * .08f);
            Fill(left, top, width, 3, line * .85f);
            Fill(left, top + height - 3, width, 3, line * .85f);
            Fill(left, top, 3, height, line * .85f);
            Fill(left + width - 3, top, 3, height, line * .85f);
            Fill(left, aim.Y * 16, 16, 16, line * .65f);

            Rectangle buffer = outline;
            buffer.Inflate(Margin, Margin);
            Rectangle visible = new((int)Main.screenPosition.X / 16 - 2, (int)Main.screenPosition.Y / 16 - 2,
                Main.screenWidth / 16 + 5, Main.screenHeight / 16 + 5);
            buffer = Rectangle.Intersect(Rectangle.Intersect(buffer, visible),
                new Rectangle(0, 0, Main.maxTilesX, Main.maxTilesY));
            for (int i = buffer.Left; i < buffer.Right; i++)
            for (int j = buffer.Top; j < buffer.Bottom; j++)
                if (Blocked(Main.tile[i, j]))
                    Fill(i * 16, j * 16, 15, 15, Color.Red * .62f);
        }
        finally { batch.End(); }
    }
}

public sealed class FoundryMap : ModMapLayer
{
    public override Position GetDefaultPosition() => new Before(IMapLayer.Pings);

    public override void Draw(ref MapOverlayDrawContext context, ref string text)
    {
        if (Main.netMode == NetmodeID.Server || !ShatteredFirmamentSystem.InMainWorld) return;
        Rectangle site = FoundryWorld.Bounds;
        if (!site.IsEmpty && Icon<FoundryBlueprint>(ref context,
            new Vector2(site.Left + .5f, site.Top + FoundryPlan.Deck(site.Width) - .5f)))
            text = Language.GetTextValue(Expedition.Prefix + "FoundryLayout.Gate");
        Point station = UnderworldTransit.Station;
        if (station != default && Icon<UnderworldPass>(ref context, (station.ToVector2() + new Vector2(10, 21)) / 16))
            text = Language.GetTextValue("Mods.FracturedRefrain.Transit.Station");
    }

    private static bool Icon<T>(ref MapOverlayDrawContext context, Vector2 position) where T : ModItem
    {
        int type = ModContent.ItemType<T>();
        Main.instance.LoadItem(type);
        Texture2D icon = TextureAssets.Item[type].Value;
        float scale = 22f / Math.Max(icon.Width, icon.Height);
        return context.Draw(icon, position, Color.White, new SpriteFrame(1, 1, 0, 0),
            scale, scale * 1.35f, Alignment.Center).IsMouseOver;
    }
}
