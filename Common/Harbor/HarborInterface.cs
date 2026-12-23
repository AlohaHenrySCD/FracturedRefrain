using System;
using System.Collections.Generic;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Items.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Harbor;

[Autoload(Side = ModSide.Client)]
public sealed class HarborInterface : ModSystem
{
    private static readonly Color Brass = new(247, 202, 134);
    private static readonly Color Foam = new(175, 245, 241);
    private static readonly Color Ink = new(14, 24, 51);
    private static string Text(string key) => Language.GetTextValue(HarborSystem.Key + key);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.gameMenu || Main.hideUI || Main.mapFullscreen || Main.netMode == NetmodeID.Server ||
            !HarborMap.Active)
            return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Harbor", Draw, InterfaceScaleType.UI));
    }

    private static void Fill(Rectangle area, Color color) => Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, color);

    private static void Label(string text, int x, int y, Color color, int width)
    {
        var font = FontAssets.MouseText.Value;
        Vector2 size = font.MeasureString(text);
        float scale = Math.Min(1f, (width - 16) / Math.Max(1, size.X));
        Utils.DrawBorderStringFourWay(Main.spriteBatch, font, text, x, y, color, Ink, size / 2, scale);
    }

    private static void Button(int x, int y, int width, string title, HarborAction action, int argument = 0)
    {
        Rectangle box = new(x - width / 2, y - 18, width, 36);
        bool hover = box.Contains(Main.mouseX, Main.mouseY);
        Color edge = hover ? Foam : Brass;
        Fill(box, edge * .92f);
        box.Inflate(-2, -2);
        Fill(box, hover ? new Color(30, 75, 94) : Ink);
        Label(title, x, y, edge, width);
        if (!hover)
            return;
        Main.LocalPlayer.mouseInterface = true;
        if (Main.mouseLeft && Main.mouseLeftRelease)
        {
            Main.mouseLeftRelease = false;
            if (action is HarborAction.Door or HarborAction.LeaveRoom)
                ModContent.GetInstance<HarborView>().UseDoor(action, argument);
            else
                HarborSystem.Request(action, (byte)argument);
        }
    }

    private static void DoorButton(int x, int y, int width, string title, HarborAction action, int id)
    {
        Button(x, y, width, title, action, id);
        if (action == HarborAction.Restore || !Main.mouseRight || !Main.mouseRightRelease ||
            Main.LocalPlayer.mouseInterface)
            return;
        // The mouse is in UI space here. Use the raw game viewport for the world hit test.
        Vector2 cursor = Vector2.Transform(new Vector2(PlayerInput.MouseX, PlayerInput.MouseY),
            Matrix.Invert(Main.GameViewMatrix.TransformationMatrix)) + Main.screenPosition;
        Point door = action switch
        {
            HarborAction.Socket or HarborAction.EnterArcade => HarborArcade.Door,
            HarborAction.LeaveArcade => HarborArcade.Entry,
            HarborAction.LeafAltar => Grove.Altar,
            HarborAction.LeaveNeon => Grove.NeonExit,
            HarborAction.Door => HarborRooms.Door(id),
            _ => HarborRooms.Entry(id)
        };
        Vector2 delta = cursor - door.ToWorldCoordinates(8, 0);
        if (action == HarborAction.LeafAltar
            ? Math.Abs(delta.X) > 64 || delta.Y is < -56 or > 32
            : Math.Abs(delta.X) > 52 || delta.Y is < -130 or > 0)
            return;
        Main.mouseRightRelease = false;
        Main.LocalPlayer.mouseInterface = true;
        if (action is HarborAction.Door or HarborAction.LeaveRoom)
            ModContent.GetInstance<HarborView>().UseDoor(action, id);
        else
            HarborSystem.Request(action);
    }

    private static bool Draw()
    {
        Player player = Main.LocalPlayer;
        if (player.dead || player.ghost || Main.playerInventory || Main.ingameOptionsWindow ||
            Main.inFancyUI || Main.drawingPlayerChat || player.talkNPC >= 0 || Main.npcShop > 0)
            return true;
        int cx = Main.screenWidth / 2, y = Main.screenHeight - 86;
        int width = Math.Min(344, Main.screenWidth - 28);
        HarborPlayer visit = player.GetModPlayer<HarborPlayer>();
        if (visit.Sailing)
        {
            Helm(visit, cx, y, width);
            return true;
        }
        if (visit.InArcade)
        {
            if (HarborSystem.Near(player, HarborArcade.Entry))
                DoorButton(cx, y, width, Text("LeaveArcade"), HarborAction.LeaveArcade, 0);
            return true;
        }
        if (visit.InNeonArcade)
        {
            if (HarborSystem.Near(player, Grove.NeonExit))
                DoorButton(cx, y, width, Text("LeaveNeon"), HarborAction.LeaveNeon, 0);
            return true;
        }
        if (visit.Room == Grove.Secret && HarborSystem.Near(player, Grove.Altar))
        {
            string key = HarborSystem.LeafPlaced ? "EnterNeon" :
                player.HasItem(ModContent.ItemType<EmeraldLeaf>()) ? "PlaceLeaf" : "LeafSlot";
            DoorButton(cx, y, width, Text(key), HarborAction.LeafAltar, 0);
            return true;
        }
        if (visit.Room >= 0)
        {
            int room = visit.Room;
            if (HarborSystem.Broken(room) || HarborSystem.Near(player, HarborRooms.Entry(room)))
                DoorButton(cx, y, width, Text("LeaveRoom"), HarborAction.LeaveRoom, room);
            return true;
        }
        if (HarborSystem.Near(player, HarborMap.Landing(visit.Region)))
        {
            if (visit.Region != 0)
                Button(cx, y - 42, width, Text("Ferry"), HarborAction.Ferry);
            Button(cx, y, width, Text("Board"), HarborAction.Board);
            return true;
        }
        if (visit.Region == Grove.Region)
            for (int id = HarborMap.Count; id < HarborRooms.Count; id++)
                if (Grove.NearDoor(player, id))
                {
                    DoorButton(cx, y, width, Text("Visit") + "  " + Text("Grove" + id), HarborAction.Door, id);
                    break;
                }
        if (visit.Region != 0)
            return true;
        if (HarborSystem.HasArcade && visit.CanLight)
        {
            HarborAction action = visit.Lit ? HarborAction.EnterArcade : HarborAction.Socket;
            DoorButton(cx, y, width, Text(action.ToString()), action, 0);
            return true;
        }
        if (HarborSystem.Near(player, HarborMap.ReturnGate))
        {
            Button(cx, y, width, Text("Return"), HarborAction.Return);
            return true;
        }
        for (int id = 0; id < HarborMap.Count; id++)
        {
            if (!HarborSystem.Near(player, HarborRooms.Door(id)))
                continue;
            bool closed = HarborSystem.Broken(id);
            string title = Text(closed ? "Restore" : "Visit") + "  " + HarborResident.NameOf(id);
            DoorButton(cx, y, width, title, closed ? HarborAction.Restore : HarborAction.Door, id);
            break;
        }
        return true;
    }

    private static void Helm(HarborPlayer visit, int x, int y, int width)
    {
        bool captain = visit.Player.whoAmI == HarborShip.Pilot;
        if (HarborShip.AtMarker && HarborShip.Heading == 0 && captain)
        {
            int top = Main.screenHeight / 2 - 82;
            Fill(new(x - width / 2 - 9, top - 24, width + 18, 191 + (HarborMap.Regions - 3) * 43), Ink * .92f);
            Label(Text("Chart"), x, top, Foam, width);
            int row = top + 39;
            for (int i = 0; i < HarborMap.Regions; i++)
            {
                if (i == visit.Region)
                    continue;
                Button(x, row, width, Text("Route" + i), HarborAction.Course, i);
                row += 43;
            }
            Button(x, row, width, Text("Turn"), HarborAction.Turn);
            return;
        }
        if (HarborShip.Docked)
        {
            if (captain)
                Button(x, y - 42, width, Text("Sail"), HarborAction.Sail);
            Button(x, y, width, Text("Land"), HarborAction.Land);
            return;
        }
        if (captain)
            Button(x, y, width, Text(HarborShip.Heading > 0 ? "Turn" : "Sail"),
                HarborShip.Heading > 0 ? HarborAction.Turn : HarborAction.Sail);
        else
            Label(Text("Passenger"), x, y, Foam, width);
    }
}
