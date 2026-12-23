using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Content.Items.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.ShamanGrove;

[Autoload(Side = ModSide.Client)]
public sealed class GroveView : ModSystem
{
    private sealed class Scene : GroveScene
    {
        private readonly Dictionary<Image, Texture2D> cache = new();

        private bool wide;

        private Texture2D Get(Image image)
        {
            if (wide != HarborSystem.WideShore)
            {
                Dispose();
                wide = HarborSystem.WideShore;
            }
            if (!cache.TryGetValue(image, out Texture2D texture) || texture.IsDisposed)
            {
                texture = new Texture2D(Main.instance.GraphicsDevice, image.Width, image.Height);
                texture.SetData(image.Render());
                cache[image] = texture;
            }
            return texture;
        }

        protected override void Draw(Image image, Rectangle dest, Rectangle source, Color tint) =>
            Main.spriteBatch.Draw(Get(image), dest, source, tint);

        internal void Dispose()
        {
            foreach (Texture2D image in cache.Values)
                image.Dispose();
            cache.Clear();
        }
    }

    private static readonly Scene Village = new();
    internal static float Mist => HarborSystem.HasGrove ? Grove.Mist(Main.LocalPlayer.Center) : 0;

    public override void Unload() => Main.QueueMainThreadAction(Village.Dispose);

    internal static void Background(SpriteBatch batch, Rectangle view, float mist)
    {
        Rectangle area = GroveScene.Landscape(Main.screenPosition.ToPoint());
        if (view.Top < area.Top)
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(view.X, view.Y, view.Width, area.Top - view.Top),
                new Color(20, 23, 45) * mist);
        Village.Sky(Main.screenPosition.ToPoint(), view, mist);
    }

    private static Rectangle View => Rectangle.Union(new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
        StarTideBackdrop.VisibleArea());
    internal static void Street() => Village.Street(Main.screenPosition.ToPoint(), View);
    internal static void Wall(int id, Point camera) => Village.Wall(id, camera);
    internal static void Opening(int id, Point camera, float reveal) => Village.Opening(id, camera, reveal);

    internal static void Surround(SpriteBatch batch, int id, Point camera, float reveal)
    {
        Rectangle area = GroveScene.Landscape(camera);
        // The opaque forest covers the normal viewport. Also seal the space
        // beyond the panorama for very large displays or a displaced camera.
        Rectangle view = View;
        if (!area.Contains(view))
        {
            void Cover(Rectangle r, Color c)
            {
                if (r.Width > 0 && r.Height > 0 && r.Intersects(view))
                    batch.Draw(TextureAssets.MagicPixel.Value, Rectangle.Intersect(r, view), c);
            }
            Color sky = new(20, 23, 45), earth = new(38, 19, 47);
            Cover(new(view.X, view.Y, view.Width, area.Top - view.Y), sky);
            Cover(new(view.X, area.Bottom, view.Width, view.Bottom - area.Bottom), earth);
            Cover(new(view.X, view.Y, area.Left - view.X, view.Height), sky);
            Cover(new(area.Right, view.Y, view.Right - area.Right, view.Height), sky);
        }
        Village.Surround(id, camera, view, reveal);
    }

    private static Vector2 LeafPosition => Grove.Altar.ToWorldCoordinates(8, -28) +
        Vector2.UnitY * (3f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f));

    internal static void DrawLeaf()
    {
        Texture2D leaf = TextureAssets.Item[ModContent.ItemType<EmeraldLeaf>()].Value;
        Vector2 pos = LeafPosition - Main.screenPosition;
        float angle = .12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 1.7f);
        for (int i = 0; i < 8; i++)
            Main.spriteBatch.Draw(leaf, pos + (i * MathHelper.PiOver4).ToRotationVector2() * 3, null,
                new Color(8, 35, 20, 0), angle, leaf.Size() * .5f, 1.1f, SpriteEffects.None, 0);
        Main.spriteBatch.Draw(leaf, pos, null, Color.White, angle, leaf.Size() * .5f, 1f, SpriteEffects.None, 0);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !Grove.Active)
            return;
        int room = Main.LocalPlayer.GetModPlayer<HarborPlayer>().Room;
        if (room == Grove.Secret && HarborSystem.LeafPlaced)
        {
            Lighting.AddLight(LeafPosition, .18f, .83f, .47f);
            if (!Main.gamePaused && Main.rand.NextBool(9))
            {
                Dust mote = Dust.NewDustPerfect(LeafPosition + Main.rand.NextVector2Circular(21, 12),
                    DustID.GreenTorch, new Vector2(0, -.55f), 120, Scale: .72f);
                mote.noGravity = true;
            }
            return;
        }
        if (Grove.Treehouse(room))
        {
            Point entry = Grove.Entry(room);
            Lighting.AddLight(entry.X, entry.Y - 3, .95f, .62f, .33f);
            for (int s = -1; s <= 1; s += 2)
                Lighting.AddLight(entry.X + s * 12, entry.Y - 5, .38f, .58f, .64f);
            return;
        }
        if (!StarTideSystem.Outdoors || Mist <= 0)
            return;
        Lighting.AddLight(Grove.Fire.ToWorldCoordinates(8, -36), 1.4f, .66f, .21f);
        for (int id = HarborMap.Count; id < Grove.Secret; id++)
            Lighting.AddLight(Grove.Door(id).ToWorldCoordinates(8, -48), .98f, .52f, .21f);
        if (Main.LocalPlayer.GetModPlayer<HarborPlayer>().Sailing)
            return;
        foreach (Rectangle line in Surfaces(Main.screenPosition.ToPoint()))
        {
            if (line.X / 16 % 5 == 0)
                Lighting.AddLight(line.Center.ToVector2(), .075f, .23f, .16f);
            if (!Main.gamePaused && Main.rand.NextBool(160))
            {
                Dust bubble = Dust.NewDustPerfect(line.Center.ToVector2(), DustID.BubbleBurst_Green,
                    new Vector2(.15f, -.55f), 80, Scale: .65f);
                bubble.noGravity = true;
            }
        }
    }

    // Only an exposed waterline can emit light, vapour or particles.
    internal static Rectangle Waterline(int x, int y)
    {
        if (!Grove.IsCursedWater(new(x, y)))
            return default;
        Tile above = Main.tile[x, y - 1], tile = Main.tile[x, y];
        if (above.LiquidAmount != 0 || above.HasUnactuatedTile &&
            Main.tileSolid[above.TileType] && !Main.tileSolidTop[above.TileType])
            return default;
        if (tile.HasUnactuatedTile && tile.BottomSlope && Main.tileSolid[tile.TileType] &&
            !Main.tileSolidTop[tile.TileType])
            return default;
        int top = 16 - Grove.WaterHeight(tile);
        int left = 16, right = 0, height = 2;
        for (int u = 0; u < 16; u++)
        {
            var (start, end) = Grove.WaterSpan(tile, u);
            if (start != top || end <= top)
                continue;
            left = Math.Min(left, u);
            right = u + 1;
            height = Math.Min(height, end - top);
        }
        return left >= right ? default : new(x * 16 + left, y * 16 + top, right - left, height);
    }

    private static IEnumerable<Rectangle> Surfaces(Point camera)
    {
        Rectangle view = View;
        view.Offset(camera);
        foreach (var (left, right, depth) in Grove.Pools)
        for (int x = Math.Max(left, view.Left / 16); x <= Math.Min(right, view.Right / 16); x++)
        for (int y = Grove.Water; y < Grove.Water + depth; y++)
        {
            Rectangle line = Waterline(x, y);
            if (!line.IsEmpty && line.Intersects(view))
                yield return line;
        }
    }

    internal static void Pools(SpriteBatch batch, Point camera, float time)
    {
        if (Main.netMode == NetmodeID.Server || !Grove.Active || Main.LocalPlayer.GetModPlayer<HarborPlayer>().Sailing)
            return;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        foreach (Rectangle surface in Surfaces(camera))
        {
            Rectangle line = surface;
            line.Offset(-camera.X, -camera.Y);
            float phase = time * 2 + surface.X * .038f;
            float pulse = .5f + .5f * MathF.Sin(phase);
            batch.Draw(pixel, line, new Color(100, 238, 163) * (.19f + .42f * pulse));
            int wave = (int)(line.Width * (.2f + .55f * pulse));
            batch.Draw(pixel, new Rectangle(line.X, line.Y, wave, 1), new Color(123, 248, 184, 0) * .4f);
            int haze = 3 + (int)(6 * pulse);
            for (int j = 1; j <= haze; j++)
                batch.Draw(pixel, new Rectangle(line.X, line.Y - j, line.Width, 1),
                    new Color(88, 181, 137) * (.155f * (1 - j / (haze + 1f))));
        }
    }
}
