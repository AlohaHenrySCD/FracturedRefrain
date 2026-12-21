using System.Collections.Generic;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.UI;

[Autoload(Side = ModSide.Client)]
public sealed class AzureLoongChoiceSystem : ModSystem
{
    private UserInterface menu;
    private AzureLoongChoiceUI choice;
    private GameTime lastUpdate;

    public override void PostSetupContent()
    {
        menu = new UserInterface();
        choice = new AzureLoongChoiceUI();
    }

    public override void UpdateUI(GameTime gameTime)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        lastUpdate = gameTime;
        int index = NPC.FindFirstNPC(ModContent.NPCType<AzureLoong>());
        bool visible = !Main.gameMenu && !Main.mapFullscreen && !Main.playerInventory && !Main.LocalPlayer.dead &&
            AzureLoongWorldSystem.Fate == AzureLoongFate.None && index >= 0 &&
            Main.npc[index].ModNPC is AzureLoong { Defeated: true } dragon &&
            Main.LocalPlayer.WithinRange(dragon.NPC.Center, AzureLoongWorldSystem.ChoiceRange);
        menu.SetState(visible ? choice : null);
        if (visible)
            menu.Update(gameTime);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index >= 0 && menu.CurrentState != null)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Loong Choice", () =>
            {
                menu.Draw(Main.spriteBatch, lastUpdate);
                return true;
            }, InterfaceScaleType.UI));
    }
}

internal sealed class AzureLoongChoiceUI : UIState
{
    public override void OnInitialize()
    {
        Width.Set(-24, 1f);
        MaxWidth.Set(580, 0);
        Height.Set(154, 0);
        HAlign = 0.5f;
        VAlign = 1f;
        Top.Set(-28, 0);
        AddButton(46, AzureLoongFate.Slain);
        AddButton(96, AzureLoongFate.Spared);
    }

    private void AddButton(int top, AzureLoongFate fate)
    {
        UIElement button = new();
        button.Top.Set(top, 0);
        button.Left.Set(12, 0);
        button.Width.Set(-24, 1f);
        button.Height.Set(44, 0);
        button.OnLeftClick += (_, _) => PacketHandler.Request(PacketType.AzureLoongFateChoice, fate);
        Append(button);
    }

    protected override void DrawSelf(SpriteBatch spriteBatch)
    {
        Rectangle panel = GetDimensions().ToRectangle();
        if (IsMouseHovering)
            Main.LocalPlayer.mouseInterface = true;
        Utils.DrawInvBG(spriteBatch, panel);
        Label("Plea", panel.Top + 24, Color.White);
        Button("Slay", Elements[0]);
        Button("Spare", Elements[1]);

        void Label(string key, int centerY, Color color)
        {
            string text = Language.GetTextValue("Mods.FracturedRefrain.Common.Loong." + key);
            float scale = System.Math.Min(1f, (panel.Width - 52) / FontAssets.MouseText.Value.MeasureString(text).X);
            Utils.DrawBorderString(spriteBatch, text, new Vector2(panel.Center.X, centerY), color, scale, 0.5f, 0.5f);
        }

        void Button(string key, UIElement button)
        {
            Rectangle rect = button.GetDimensions().ToRectangle();
            bool hover = button.IsMouseHovering;
            Utils.DrawInvBG(spriteBatch, rect, hover ? new Color(66, 112, 152) : new Color(31, 49, 95));
            Label(key, rect.Center.Y, hover ? Color.Gold : Color.White);
        }
    }
}
