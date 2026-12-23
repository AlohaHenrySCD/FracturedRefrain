using FracturedRefrain.Content.Items.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Content.Tiles.SteelShudder;

internal sealed class RefrigeratorTile : ModTile
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        Main.tileSpelunker[Type] = Main.tileContainer[Type] = Main.tileShine2[Type] = true;
        Main.tileShine[Type] = 1200;
        Main.tileOreFinderPriority[Type] = 500;
        Main.tileLavaDeath[Type] = false;
        TileID.Sets.BasicChest[Type] = TileID.Sets.IsAContainer[Type] = true;
        TileID.Sets.AvoidedByNPCs[Type] = TileID.Sets.InteractibleByNPCs[Type] = true;
        TileID.Sets.FriendlyFairyCanLureTo[Type] = true;
        TileID.Sets.GeneralPlacementTiles[Type] = false;
        AdjTiles = [TileID.Containers];
        AddMapEntry(new Color(217, 186, 115), CreateMapEntryName(), MapChestName);

        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style2x2);
        data.LavaDeath = false;
        data.Origin = new Point16(0, 1);
        data.CoordinateHeights = [16, 18];
        data.AnchorBottom = new AnchorData(AnchorType.SolidTile | AnchorType.SolidWithTop | AnchorType.SolidSide, 2, 0);
        data.AnchorInvalidTiles = [TileID.MagicalIceBlock, TileID.Boulder, TileID.BouncyBoulder,
            TileID.LifeCrystalBoulder, TileID.RollingCactus];
        data.HookCheckIfCanPlace = new PlacementHook(CheckSlot, -1, 0, true);
        data.HookPostPlaceMyPlayer = new PlacementHook(Chest.AfterPlacement_Hook, -1, 0, false);
        TileObjectData.addTile(Type);
    }

    // CheckModTile reuses this hook for existing boxes, even when the last slot is occupied.
    private static int CheckSlot(int x, int y, int type, int style, int direction, int alternate)
    {
        Tile tile = Main.tile[x, y];
        if (tile.HasTile && tile.TileType == type)
            return 0;
        return Chest.FindEmptyChest(x, y);
    }

    public override LocalizedText DefaultContainerName(int frameX, int frameY) => this.GetLocalization("ContainerName");

    private static (int left, int top) Origin(int i, int j)
    {
        Tile tile = Main.tile[i, j];
        return (i - tile.TileFrameX / 18, j - tile.TileFrameY / 18);
    }

    private static string ChestName(int i, int j)
    {
        var (left, top) = Origin(i, j);
        int id = Chest.FindChest(left, top);
        return id < 0 ? string.Empty : Main.chest[id].name;
    }

    private static string MapChestName(string name, int i, int j)
    {
        string label = ChestName(i, j);
        return string.IsNullOrEmpty(label) ? name : $"{name}: {label}";
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override void KillMultiTile(int i, int j, int frameX, int frameY)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Chest.DestroyChest(i, j);
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Player player = Main.LocalPlayer;
        var (left, top) = Origin(i, j);
        Main.mouseRightRelease = false;
        player.CloseSign();
        player.SetTalkNPC(-1);
        Main.npcChatCornerItem = 0;
        Main.npcChatText = string.Empty;
        if (Main.editChest)
        {
            SoundEngine.PlaySound(SoundID.MenuTick);
            Main.editChest = false;
        }
        if (player.editedChestName)
        {
            if (player.chest >= 0 && Main.chest[player.chest] is Chest chest)
                NetMessage.SendData(MessageID.SyncPlayerChest, text: NetworkText.FromLiteral(chest.name),
                    number: player.chest, number2: 1f);
            player.editedChestName = false;
        }

        if (player.chest >= 0 && player.chestX == left && player.chestY == top)
        {
            player.chest = -1;
            SoundEngine.PlaySound(SoundID.MenuClose);
            Recipe.FindRecipes();
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            NetMessage.SendData(MessageID.RequestChestOpen, number: left, number2: top);
            Main.stackSplit = 600;
        }
        else
        {
            int id = Chest.FindChest(left, top);
            if (id < 0)
                return false;
            Main.stackSplit = 600;
            SoundEngine.PlaySound(player.chest < 0 ? SoundID.MenuOpen : SoundID.MenuTick);
            player.OpenChest(left, top, id);
            Recipe.FindRecipes();
        }
        return true;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconText = ChestName(i, j);
        player.cursorItemIconID = string.IsNullOrEmpty(player.cursorItemIconText) ? ModContent.ItemType<Refrigerator>() : -1;
    }

    public override void MouseOverFar(int i, int j)
    {
        MouseOver(i, j);
        if (string.IsNullOrEmpty(Main.LocalPlayer.cursorItemIconText))
        {
            Main.LocalPlayer.cursorItemIconEnabled = false;
            Main.LocalPlayer.cursorItemIconID = ItemID.None;
        }
    }
}
