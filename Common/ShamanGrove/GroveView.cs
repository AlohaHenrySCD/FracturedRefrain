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

        internal Texture2D Get(Image image)
        {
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
    internal static float Mist => HarborSystem.HasGrove ? Grove.Mist(Main.LocalPlayer.Center.X / 16) : 0;

    public override void Unload() => Main.QueueMainThreadAction(Village.Dispose);

    internal static void Background(SpriteBatch batch, Rectangle view, float mist)
    {
        Rectangle area = GroveScene.Landscape(Main.screenPosition.ToPoint());
        if (view.Top < area.Top)
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(view.X, view.Y, view.Width, area.Top - view.Top),
                new Color(20, 23, 45) * mist);
        if (view.Bottom > area.Bottom)
            batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(view.X, area.Bottom, view.Width, view.Bottom - area.Bottom),
                new Color(38, 19, 47) * mist);
        Texture2D image = Village.Get(new(GroveScene.Plate.Sky));
        for (int i = -1; i <= 1; i++)
        {
            Rectangle panel = area;
            panel.X += i * area.Width;
            if (view.Intersects(panel))
                batch.Draw(image, panel, null, Color.White * mist, 0, Vector2.Zero,
                    i == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
        }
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
        foreach (var (left, right, _) in Grove.Pools)
            for (int x = left + 4; x < right; x += 9)
                Lighting.AddLight(x, Grove.Water, .35f, .08f, .53f);
    }

    // Tint only the remaining water. Draining a basin exposes its real bottom.
    internal static void Pools(SpriteBatch batch, Point camera, float time)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        foreach (var (left, right, depth) in Grove.Pools)
        for (int x = left; x <= right; x++)
        {
            int u = x * 16 - camera.X;
            if (u < -16 || u > Main.screenWidth)
                continue;
            for (int y = Grove.Water; y < Grove.Water + depth; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.LiquidType != LiquidID.Water || t.LiquidAmount == 0)
                    continue;
                int height = (t.LiquidAmount + 15) / 16, top = (y + 1) * 16 - height - camera.Y;
                batch.Draw(pixel, new Rectangle(u, top, 16, height), new Color(68, 17, 87) * .69f);
                if (Main.tile[x, y - 1].LiquidAmount == 0)
                {
                    float glow = .63f + .32f * MathF.Sin(time * 2 + x * .62f);
                    batch.Draw(pixel, new Rectangle(u, top, 16, 3), new Color(219, 122, 253) * glow);
                }
            }
        }
    }
}
