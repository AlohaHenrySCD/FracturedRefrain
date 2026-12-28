using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.UI;

[Autoload(Side = ModSide.Client)]
public sealed partial class MidnightTrainSystem : ModSystem
{
    private const string Path = "FracturedRefrain/Assets/UI/MidnightTrain/";
    private const int Duration = 480;
    private enum View { Hidden, Ride, Front, Back, Unfolded }
    private enum Action { None, Paper, Skip, Turn, Unfold, Replay, Close }

    private Asset<Texture2D> carriage, fog, passenger, doll, ticket;
    private View view;
    private Action hovered;
    private int ticks, quietDelay;
    private bool captured, leftDown, showStub, overStub;
    private Vector2 stub;

    private static string Text(string key) => Language.GetTextValue("Mods.FracturedRefrain.MidnightTrain." + key);

    public override void Load()
    {
        carriage = ModContent.Request<Texture2D>(Path + "Carriage");
        fog = ModContent.Request<Texture2D>(Path + "Fog");
        passenger = ModContent.Request<Texture2D>(Path + "Passenger");
        ticket = ModContent.Request<Texture2D>(Path + "Ticket");
        doll = ModContent.Request<Texture2D>("FracturedRefrain/Content/NPCs/Fer_Barnaby");
    }

    public override void OnWorldUnload()
    {
        view = View.Hidden;
        quietDelay = 0;
        captured = leftDown = showStub = false;
    }

    private static bool CanView(Player player) =>
        !Main.gameMenu && Main.hasFocus && !Main.hideUI && !Main.mapFullscreen && !Main.playerInventory &&
        !Main.drawingPlayerChat && !Main.ingameOptionsWindow && player.active && !player.dead && !player.ghost &&
        player.talkNPC < 0 && player.sign < 0 && player.chest == -1 && ShatteredFirmamentSystem.InMainWorld;

    // Only when the pointer approaches one's own stopped minecart.
    internal bool HoverCart(Player player, bool pressed)
    {
        if (view != View.Hidden || quietDelay > 0 || !CanView(player) || Main.SmartInteractNPC >= 0 ||
            Main.SmartInteractShowingGenuine || PrehardmodeCluesPlayer.Danger(player))
            return false;

        stub = player.Center + new Vector2(29 * player.direction, -8);
        Vector2 delta = Main.MouseWorld - stub;
        showStub = true;
        overStub = Math.Abs(delta.X) <= 19 && Math.Abs(delta.Y) <= 13;
        if (!pressed || !overStub)
            return false;
        showStub = false;
        Show(View.Front);
        return true;
    }

    private void Show(View next)
    {
        // Completing or skipping the ride delivers the ticket. Closing a ticket
        // for safety must never restart a ride the player has already seen.
        if (next == View.Front)
            Main.LocalPlayer.GetModPlayer<MidnightTrainPlayer>().MarkRead();
        view = next;
        hovered = Action.None;
        ticks = 0;
    }

    internal bool CapturesUse => captured;

    public override void UpdateUI(GameTime gameTime)
    {
        showStub = false;
        if (Main.gameMenu)
        {
            Show(View.Hidden);
            return;
        }
        Player player = Main.LocalPlayer;
        var rider = player.GetModPlayer<MidnightTrainPlayer>();
        if (view == View.Hidden && !rider.Unread)
        {
            quietDelay = 0;
            return;
        }
        if (!CanView(player) || !rider.HasTicket || PrehardmodeCluesPlayer.Danger(player))
        {
            quietDelay = 90;
            Show(View.Hidden);
            return;
        }

        if (quietDelay > 0 && --quietDelay > 0)
            return;
        if (view == View.Hidden)
            Show(View.Ride);
        ticks++;
        if (view == View.Ride)
        {
            if (ticks == 39)
                SoundEngine.PlaySound(new SoundStyle(Path + "Bell") { Volume = 0.5f });
            if (ticks >= Duration)
            {
                Show(View.Front);
                return;
            }
        }
    }

    // UpdateUI still sees the previous pointer. Use the new unscaled sample before
    // TriggersSet.CopyInto decides whether the player can use an item.
    public override void PostUpdateInput()
    {
        if (Main.gameMenu || !Main.hasFocus)
        {
            leftDown = true;
            return;
        }
        bool pressed = Main.mouseLeft && !leftDown;
        leftDown = Main.mouseLeft;
        if (!leftDown) captured = false;
        // CopyInto clears blockMouse on release even if no draw took place.
        // mouseInterface belongs to other UI and is only reset during drawing.
        if (captured) Main.blockMouse = true;
        if (view == View.Hidden) return;

        float ui = 1f / Main.UIScale;
        int width = (int)(Main.screenWidth * ui), height = (int)(Main.screenHeight * ui);
        Point mouse = new((int)(Main.mouseX * ui), (int)(Main.mouseY * ui));
        hovered = HitTest(mouse, CentreFor(width, height), ScaleFor(width, height));
        if (pressed && hovered != Action.None && !Main.LocalPlayer.mouseInterface && !Main.blockMouse)
        {
            captured = true;
            Main.blockMouse = true;
            Main.mouseLeftRelease = false;
            if (hovered == Action.Paper) return;
            SoundEngine.PlaySound(SoundID.MenuTick);
            Show(hovered switch
            {
                Action.Skip => View.Front,
                Action.Turn => view == View.Front ? View.Back : View.Front,
                Action.Unfold => View.Unfolded,
                Action.Replay => View.Ride,
                _ => View.Hidden
            });
        }
        else if (view == View.Front && ticks > 600 && hovered is Action.None or Action.Paper)
            Show(View.Hidden);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (view == View.Hidden && !showStub)
            return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(index < 0 ? layers.Count : index, new LegacyGameInterfaceLayer(
            "FracturedRefrain: Midnight Train", Draw, showStub ? InterfaceScaleType.Game : InterfaceScaleType.UI));
    }

    private bool Draw()
    {
        if (showStub)
        {
            Main.spriteBatch.Draw(ticket.Value, stub - Main.screenPosition, new Rectangle(0, 0, 224, 84),
                overStub ? Color.White : Color.White * 0.8f, -0.1f, new Vector2(112, 42), 0.125f, SpriteEffects.None, 0);
            if (overStub)
                Main.instance.MouseText(Text("Inspect"));
        }
        else if (view != View.Hidden)
        {
            if (view == View.Ride)
                DrawRide();
            else
                DrawTicket();
            DrawActions();
        }
        return true;
    }
}
