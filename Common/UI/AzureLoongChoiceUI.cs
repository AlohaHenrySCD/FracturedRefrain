using System.Collections.Generic;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.UI;

[Autoload(Side = ModSide.Client)]
public sealed class AzureLoongChoiceSystem : ModSystem
{
    private Rectangle panel, slay, spare;
    private AzureLoongFate hover;
    private bool visible, leftDown;

    public override void OnWorldUnload() => visible = leftDown = false;

    public override void UpdateUI(GameTime gameTime)
    {
        // UpdateUI and the UI layer both use UI pixels. Never divide the mouse by UIScale again.
        Player player = Main.LocalPlayer;
        bool pressed = visible && Main.hasFocus && Main.mouseLeft && !leftDown;
        leftDown = Main.mouseLeft || !Main.hasFocus;
        visible = !Main.mapFullscreen && !Main.playerInventory && player.talkNPC < 0 && !Main.drawingPlayerChat &&
            AzureLoongWorldSystem.FindChoice(player) != null;
        if (!visible)
        {
            hover = AzureLoongFate.None;
            return;
        }

        int width = System.Math.Min(580, Main.screenWidth - 24);
        panel = new Rectangle((Main.screenWidth - width) / 2, Main.screenHeight - 182, width, 154);
        slay = new Rectangle(panel.Left + 12, panel.Top + 46, width - 24, 44);
        spare = new Rectangle(panel.Left + 12, panel.Top + 96, width - 24, 44);
        Point mouse = new(Main.mouseX, Main.mouseY);
        hover = slay.Contains(mouse) ? AzureLoongFate.Slain :
            spare.Contains(mouse) ? AzureLoongFate.Spared : AzureLoongFate.None;
        if (panel.Contains(mouse))
            player.mouseInterface = true;
        if (pressed && hover != AzureLoongFate.None)
        {
            Main.mouseLeftRelease = false;
            SoundEngine.PlaySound(SoundID.MenuTick);
            PacketHandler.Request(PacketType.AzureLoongFateChoice, hover);
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!visible)
            return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index,
            new LegacyGameInterfaceLayer("FracturedRefrain: Loong Choice", Draw, InterfaceScaleType.UI));
    }

    private bool Draw()
    {
        SpriteBatch spriteBatch = Main.spriteBatch;
        if (panel.Contains(Main.mouseX, Main.mouseY))
            Main.LocalPlayer.mouseInterface = true;
        Utils.DrawInvBG(spriteBatch, panel);
        Label("Plea", panel.Top + 24, Color.White);
        Button("Slay", slay, hover == AzureLoongFate.Slain);
        Button("Spare", spare, hover == AzureLoongFate.Spared);
        return true;

        void Label(string key, int centerY, Color color)
        {
            string text = Language.GetTextValue("Mods.FracturedRefrain.Common.Loong." + key);
            float scale = System.Math.Min(1f, (panel.Width - 52) / FontAssets.MouseText.Value.MeasureString(text).X);
            Utils.DrawBorderString(spriteBatch, text, new Vector2(panel.Center.X, centerY), color, scale, 0.5f, 0.5f);
        }

        void Button(string key, Rectangle rect, bool highlighted)
        {
            if (highlighted)
            {
                Rectangle border = rect;
                border.Inflate(2, 2);
                Utils.DrawInvBG(spriteBatch, border, Color.Gold);
            }
            Utils.DrawInvBG(spriteBatch, rect, highlighted ? new Color(55, 127, 170) : new Color(31, 49, 95));
            Label(key, rect.Center.Y, highlighted ? Color.Gold : Color.White);
        }
    }
}
