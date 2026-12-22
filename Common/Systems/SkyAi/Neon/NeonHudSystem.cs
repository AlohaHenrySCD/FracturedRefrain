using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Graphics.Capture;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Systems.SkyAi.Neon;

public sealed class NeonHudSystem : ModSystem
{
    private static SkyAiSession bound;
    private static int savedMapStyle;
    private static bool savedHideUI, held;

    internal static bool IsMaskingActive => bound != null;

    internal static bool InMenu => Main.ingameOptionsWindow || Main.inFancyUI ||
        Main.InGameUI.CurrentState != null || PlayerInput.CurrentlyRebinding || Main.setKey != -1;

    private static bool UnsafeToHide => Main.mouseItem is { IsAir: false } || Main.editSign || Main.editChest ||
        Main.hairWindow || Main.clothesWindow || Main.InReforgeMenu || Main.InGuideCraftMenu ||
        Main.CreativeMenu.Enabled || PlayerInput.InBuildingMode ||
        (!InMenu && !Main.drawingPlayerChat && Main.CurrentInputTextTakerOverride != null) ||
        CaptureManager.Instance is { Active: true } or { IsCapturing: true };

    internal static bool CanEnter(Player player) => Main.netMode != NetmodeID.Server && player == Main.LocalPlayer &&
        SkyAiEncounterSystem.Alive(player) && !Main.gameMenu && !UnsafeToHide && !InMenu &&
        Main.CurrentInputTextTakerOverride == null;

    private static bool ActiveFor(Player player) => bound != null && Main.netMode != NetmodeID.Server &&
        player == Main.LocalPlayer && !Main.gameMenu && !player.creativeGodMode &&
        SkyAiEncounterSystem.LocalSession == bound && SkyAiEncounterSystem.IsMember(player.whoAmI, SkyAiKind.Neon, bound.Id);

    internal static bool Begin(Player player, SkyAiSession session)
    {
        if (!CanEnter(player) || bound != null)
            return false;
        bound = session;
        savedMapStyle = Main.mapStyle;
        savedHideUI = Main.hideUI;
        held = InventoryDown();
        SuppressUI(player);
        return true;
    }

    internal static void End(SkyAiSession session)
    {
        if (bound == null || bound != session)
            return;
        bound = null;
        if (held && !Main.gameMenu)
            Main.LocalPlayer.releaseInventory = false;
        held = false;
        Main.mapStyle = savedMapStyle;
        Main.hideUI = savedHideUI;
        Main.mapFullscreen = false;
        // With a live mouse stack, closing inventory makes vanilla dropItemCheck
        // transfer it or drop it on the ground. Leave the slot available on this abort.
        Main.playerInventory = Main.mouseItem is { IsAir: false } && !Main.gameMenu && !Main.LocalPlayer.dead;
    }

    private static void SuppressUI(Player player)
    {
        if (player.talkNPC >= 0)
        {
            player.SetTalkNPC(-1);
            Main.npcChatText = "";
            Main.npcChatCornerItem = 0;
        }
        if (Main.npcShop != 0)
            Main.SetNPCShopIndex(0);
        if (player.chest != -1)
        {
            player.OpenChest(player.chestX, player.chestY, -1);
            Recipe.FindRecipes();
        }
        if (player.sign >= 0)
            player.CloseSign();
        if (player.tileEntityAnchor.InUse)
            player.tileEntityAnchor.Clear();
        Main.mapFullscreen = Main.hideUI = Main.playerInventory = false;
        Main.mapStyle = 0;
    }

    internal static bool Maintain()
    {
        if (bound == null)
            return false;
        if (!ActiveFor(Main.LocalPlayer) || UnsafeToHide)
        {
            SkyAiSession previous = bound;
            if (SkyAiEncounterSystem.LocalSession == previous)
                SkyAiEncounterSystem.AbortLocal();
            End(previous);
            return false;
        }
        SuppressUI(Main.LocalPlayer);
        return true;
    }

    public override void Load()
    {
        if (Main.dedServ)
            return;
        On_IngameOptions.Close += CloseOptions;
        On_IngameFancyUI.Close += CloseFancy;
        On_Player.TileInteractionsUse += UseTile;
    }

    public override void Unload()
    {
        End(bound);
        if (Main.dedServ)
            return;
        On_IngameOptions.Close -= CloseOptions;
        On_IngameFancyUI.Close -= CloseFancy;
        On_Player.TileInteractionsUse -= UseTile;
    }

    public override void OnWorldUnload() => End(bound);
    public override void ClearWorld() => End(bound);

    // Closing from a mouse click can happen during Draw, after PostUpdateEverything.
    private static void CloseOptions(On_IngameOptions.orig_Close orig)
    {
        orig();
        if (ActiveFor(Main.LocalPlayer))
            Main.playerInventory = false;
    }

    private static void CloseFancy(On_IngameFancyUI.orig_Close orig)
    {
        orig();
        if (ActiveFor(Main.LocalPlayer))
            Main.playerInventory = false;
    }

    // Keep controlUseTile available for alternate weapon attacks.
    private static void UseTile(On_Player.orig_TileInteractionsUse orig, Player self, int x, int y)
    {
        if (ActiveFor(self) && WorldGen.InWorld(x, y))
        {
            ushort type = Main.tile[x, y].TileType;
            if (Main.tileContainer[type] || Main.tileSign[type] || TileID.Sets.BasicDresser[type] ||
                TileID.Sets.BasicChest[type] || type is TileID.PiggyBank or TileID.Safes or TileID.DefendersForge
                    or TileID.VoidVault or TileID.DisplayDoll or TileID.HatRack)
                return;
        }
        orig(self, x, y);
    }

    private static bool InventoryDown() => Keyboard.GetState().IsKeyDown(Keys.Escape) ||
        PlayerInput.Triggers.Current.Inventory || PlayerInput.Triggers.JustPressed.Inventory;

    public override void PostUpdateInput()
    {
        if (!Maintain())
            return;
        // Main.keyState is refreshed *after* this hook. Chat consumes that fresh ESC this tick.
        // Clearing Current also clears the Old snapshot used by the next TriggersPack.Reset.
        bool down = InventoryDown();
        bool pressed = down && !held;
        held = down;
        bool menu = InMenu;
        bool editing = Main.drawingPlayerChat || Main.CurrentInputTextTakerOverride != null ||
            PlayerInput.CurrentlyRebinding || PlayerInput.NavigatorRebindingLock > 0 || Main.setKey != -1;
        bool forward = menu && pressed && !editing;
        Filter(PlayerInput.Triggers.Current, forward);
        Filter(PlayerInput.Triggers.JustPressed, forward);
        if (!menu && pressed && !editing)
            IngameOptions.Open();
    }

    private static void Filter(TriggersSet keys, bool forwardInventory)
    {
        keys.Inventory = forwardInventory;
        keys.MapFull = keys.MapStyle = keys.MapZoomIn = keys.MapZoomOut = false;
        keys.MapAlphaUp = keys.MapAlphaDown = false;
        keys.Loadout1 = keys.Loadout2 = keys.Loadout3 = false;
        keys.OpenCreativePowersMenu = keys.ToggleCameraMode = false;
    }

    public override void PostUpdateEverything() => Maintain();
    // The full-screen and overlay map passes both precede ModifyInterfaceLayers.
    public override void ModifyScreenPosition() => Maintain();

    private static bool CombatLayer(GameInterfaceLayer layer) => layer.Name is
        "Vanilla: Hotbar" or "Vanilla: Radial Hotbars" or "Vanilla: Inventory" or
        "Vanilla: Resource Bars" or "Vanilla: Map / Minimap" or "Vanilla: Entity Health Bars" or
        "Vanilla: Invasion Progress Bars" or "Vanilla: Info Accessories Bar" or
        "Vanilla: Builder Accessories Bar" or "Vanilla: Settings Button" or
        "Vanilla: MP Player Names" or "Vanilla: Emote Bubbles" or "Vanilla: Entity Markers" or
        "Vanilla: Smart Cursor Targets" or "Vanilla: Laser Ruler" or "Vanilla: Ruler" or
        "Vanilla: Gamepad Lock On" or "Vanilla: Tile Grid Option" or "Vanilla: Town NPC House Banners" or
        "Vanilla: Wire Selection" or "Vanilla: Achievement Complete Popups" or
        "Vanilla: Diagnose Net" or "Vanilla: Diagnose Video" or "Vanilla: Sign Tile Bubble" or
        "Vanilla: Hair Window" or "Vanilla: Dresser Window" or "Vanilla: NPC / Sign Dialog" or
        "Vanilla: Mouse Text" or "Vanilla: Debug Stuff" or "Vanilla: Mouse Item / NPC Head" or
        "Vanilla: Mouse Over" or "Vanilla: Interact Item Icon" or
        "Vanilla: Hide UI Toggle" or "Vanilla: Capture Manager Check" or "FracturedRefrain: Wyrm Radar" or "FracturedRefrain: Sky AI Arcade";

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!Maintain())
            return;
        if (!layers.Exists(layer => layer.Name == "Vanilla: Ingame Options" && layer.Active))
        {
            SkyAiEncounterSystem.AbortLocal();
            return;
        }
        layers.RemoveAll(CombatLayer);
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Ingame Options");
        layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: NeonScan", DrawScan, InterfaceScaleType.None));
    }

    private static bool DrawScan()
    {
        if (!ActiveFor(Main.LocalPlayer))
            return true;
        int w = Main.screenWidth, h = Main.screenHeight;
        int t = (int)(Main.GameUpdateCount % 54000);
        if (w < 16 || h < 16)
            return true;
        int edgeX = w * 8 / 100, edgeY = h * 8 / 100;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color cyan = new(32, 220, 236), pink = new(255, 76, 172);
        for (int y = t % 6; y < h; y += 6)
            Main.spriteBatch.Draw(pixel, new Rectangle(0, y, w, 1), new Rectangle(0, 0, 1, 1), new Color(21, 19, 47) * 0.10f);

        // Broken signal over the former hotbar, resources, minimap and boss bar.
        int span = Math.Min(480, w / 3);
        for (int i = 0; i < 64; i++)
        {
            int n = i * 157 + t / 3 * 43;
            int x = n % span, y = n * 17 % edgeY;
            if (i % 4 == 1)
                x = w - span + x;
            if (i % 4 == 2)
            {
                x += (w - span) / 2;
                y = h - 1 - y;
            }
            if (i % 4 == 3)
            {
                x = w - edgeX + n % edgeX;
                y += edgeY * 2;
            }
            Main.spriteBatch.Draw(pixel, new Rectangle(x, y, 2 + n % 19, 1 + n % 3), new Rectangle(0, 0, 1, 1),
                (i % 2 == 0 ? cyan : pink) * 0.22f);
        }
        if (t % 45 < 3)
        {
            for (int i = 0; i < 12; i++)
            {
                int y = (t * 17 + i * 83) % h;
                int x = i % 2 == 0 ? 0 : w - edgeX;
                int shift = (i % 2 == 0 ? -1 : 1) * (2 + t % 45 * 2);
                Main.spriteBatch.Draw(pixel, new Rectangle(x, y, edgeX, 3 + i % 5), new Rectangle(0, 0, 1, 1), cyan * 0.24f);
                Main.spriteBatch.Draw(pixel, new Rectangle(x + shift, y + 2, edgeX, 3), new Rectangle(0, 0, 1, 1), pink * 0.32f);
            }
        }
        return true;
    }
}
