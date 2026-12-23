using System;
using System.Collections.Generic;
using FracturedRefrain.Content.Items.SteelShudder.Tools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.SteelShudder;

[Autoload(Side = ModSide.Client)]
internal sealed class SteelCameraSystem : ModSystem
{
    private GraphicsDevice device;
    private bool requested, released, inWorld;
    private int slot;
    private Texture2D preview;
    private byte[] pixels;

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server) return;
        On_Main.DoDraw += Draw;
        device = Main.instance.GraphicsDevice;
        device.DeviceResetting += Reset;
        device.DeviceReset += Reset;
    }

    public override void Unload()
    {
        if (device == null) return;
        On_Main.DoDraw -= Draw;
        device.DeviceResetting -= Reset;
        device.DeviceReset -= Reset;
        OnWorldUnload();
    }

    public override void OnWorldLoad() => inWorld = true;

    public override void OnWorldUnload()
    {
        inWorld = false;
        requested = false;
        Main.QueueMainThreadAction(() => Reset(null, EventArgs.Empty));
    }

    private void Reset(object sender, EventArgs args)
    {
        Cancel();
        PhotoTextureCache.Clear();
    }

    private void Cancel()
    {
        requested = released = false;
        pixels = null;
        preview?.Dispose();
        preview = null;
    }

    private bool Ready(Player p) => !Main.gameMenu && !Main.mapFullscreen && !Main.playerInventory &&
        Main.BlackFadeIn <= 0 && !Main.inFancyUI && !Main.ingameOptionsWindow && !Main.drawingPlayerChat && Main.hasFocus &&
        inWorld && !WorldGen.gen && !WorldGen.generatingWorld && p.talkNPC < 0 && p.sign < 0 && p.chest == -1 &&
        SteelNetwork.Holding(p, slot) && p.HeldItem.ModItem is SteelCamera &&
        !device.IsDisposed && device.GraphicsDeviceStatus == GraphicsDeviceStatus.Normal;

    internal static void Request(Player player)
    {
        var camera = ModContent.GetInstance<SteelCameraSystem>();
        if (camera.requested || camera.preview != null) return;
        camera.slot = player.selectedItem;
        camera.requested = camera.Ready(player);
    }

    private void Draw(On_Main.orig_DoDraw orig, Main main, GameTime time)
    {
        PhotoTextureCache.BeginDraw();
        bool capture = requested;
        requested = false;
        if (!capture || !Ready(Main.LocalPlayer))
        {
            if (preview != null && !Ready(Main.LocalPlayer)) Cancel();
            orig(main, time);
            // F11 skips every vanilla interface layer. Keep the confirmation usable
            // without changing the player's HUD setting or recording the preview.
            if (Main.hideUI && preview != null && Ready(Main.LocalPlayer))
            {
                PlayerInput.SetZoom_UI();
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    null, null, null, Main.UIScaleMatrix);
                try
                {
                    Show();
                    Main.DrawCursor(Main.DrawThickCursor());
                }
                finally
                {
                    Main.spriteBatch.End();
                    PlayerInput.SetZoom_Unscaled();
                }
            }
            return;
        }

        bool hidden = Main.hideUI;
        try
        {
            Main.hideUI = true;
            orig(main, time);
            if (!Ready(Main.LocalPlayer)) return;
            // DoDraw has resolved scene filters, but Game.EndDraw has not presented yet.
            try
            {
                var buffer = device.PresentationParameters;
                int width = buffer.BackBufferWidth, height = buffer.BackBufferHeight;
                if (width <= 0 || height <= 0 || width > 16384 || height > 16384 ||
                    (long)width * height > 8192 * 4320 || buffer.BackBufferFormat != SurfaceFormat.Color)
                    return;
                var source = new Color[width * height];
                device.GetBackBufferData<Color>(source);
                pixels = PhotoCodec.Encode(source, width, height);
                preview = PhotoTextureCache.Upload(pixels);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException)
            {
                Cancel();
                Mod.Logger.Warn("Unable to read the game back buffer", ex);
            }
        }
        finally { Main.hideUI = hidden; }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (preview == null || Main.hideUI) return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index,
            new LegacyGameInterfaceLayer("FracturedRefrain: Photo", Show, InterfaceScaleType.UI));
    }

    private static void Fill(Rectangle rect, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, rect, color);

    private static void Label(string key, Rectangle box, Color color)
    {
        string text = Language.GetTextValue("Mods.FracturedRefrain.SteelShudder." + key);
        var font = FontAssets.MouseText.Value;
        Vector2 size = font.MeasureString(text);
        float scale = Math.Min(1, (box.Width - 12) / Math.Max(1, size.X));
        Utils.DrawBorderStringFourWay(Main.spriteBatch, font, text, box.Center.X, box.Center.Y, color,
            Color.Black, size / 2, scale);
    }

    private bool Show()
    {
        if (preview == null || !Ready(Main.LocalPlayer)) return true;
        Player player = Main.LocalPlayer;
        player.mouseInterface = true;
        bool click = Main.mouseLeft && released;
        released = !Main.mouseLeft;
        int width = Math.Min(480, Math.Min(Main.screenWidth - 48, (Main.screenHeight - 124) * 16 / 9));
        if (width < 120) return true;
        int height = width * 9 / 16;
        int x = (Main.screenWidth - width) / 2, y = (Main.screenHeight - height - 80) / 2;
        Color ink = new(16, 27, 41), brass = new(249, 202, 134), mint = new(156, 245, 221);
        Fill(new(x - 12, y - 12, width + 24, height + 100), ink);
        Fill(new(x - 2, y - 2, width + 4, height + 4), brass);
        Main.spriteBatch.Draw(preview, new Rectangle(x, y, width, height), Color.White);
        Label("PhotoNotice", new(x, y + height + 4, width, 34), Color.White);
        bool Button(int index, string text)
        {
            int w = (width - 12) / 3;
            Rectangle box = new(x + index * (w + 6), y + height + 40, w, 36);
            bool hover = box.Contains(Main.mouseX, Main.mouseY);
            Color tint = hover ? mint : brass;
            Fill(box, tint);
            box.Inflate(-2, -2);
            Fill(box, hover ? new Color(32, 75, 84) : ink);
            Label(text, box, tint);
            return hover && click && (Main.hideUI || Main.mouseLeftRelease);
        }
        bool print = Button(0, "PhotoTake"), retry = Button(1, "PhotoRetry"), cancel = Button(2, "PhotoCancel");
        if (print || retry || cancel)
        {
            Main.mouseLeftRelease = false;
            if (print) SteelNetwork.Capture(player, pixels);
            // The interface layer still has the preview queued in its SpriteBatch.
            Main.QueueMainThreadAction(Cancel);
            if (retry) Main.QueueMainThreadAction(() => Request(player));
        }
        return true;
    }
}
