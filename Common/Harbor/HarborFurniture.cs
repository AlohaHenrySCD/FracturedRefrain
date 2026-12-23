using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Harbor;

public abstract class HarborFurnishing<T>(int silver, int width, int height) : ModItem where T : HarborFurniture
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<T>());
        Item.width = width;
        Item.height = height;
        Item.value = Item.buyPrice(silver: silver);
    }
}

public abstract class HarborFurniture(int width, int height, Color color, bool hanging = false) : ModTile
{
    // All sheets use 16 px cells with 2 px gaps, including the bottom row.
    protected const int Stride = 18;
    internal Color MapColor => color;
    protected int Width => width;
    protected int Height => height;
    protected virtual void Configure(TileObjectData data) { }

    public sealed override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileLavaDeath[Type] = true;
        TileID.Sets.DisableSmartCursor[Type] = true;
        DustType = DustID.BorealWood;
        AddMapEntry(MapColor, Language.GetText($"Mods.FracturedRefrain.Items.{Name[..^4]}.DisplayName"));

        var data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style1x1);
        data.Width = width;
        data.Height = height;
        data.Origin = new Point16(width / 2, hanging ? 0 : height - 1);
        data.CoordinateHeights = new int[height];
        Array.Fill(data.CoordinateHeights, 16);
        data.StyleHorizontal = true;
        data.FlattenAnchors = false;
        data.AnchorBottom = hanging ? AnchorData.Empty : new AnchorData(
            AnchorType.SolidTile | AnchorType.SolidWithTop, width, 0);
        Configure(data);
        if (hanging)
        {
            TileID.Sets.FramesOnKillWall[Type] = true;
            data.AnchorWall = true;
            TileObjectData.newAlternate.CopyFrom(data);
            TileObjectData.newAlternate.AnchorWall = false;
            TileObjectData.newAlternate.AnchorTop = new AnchorData(
                AnchorType.SolidTile | AnchorType.PlatformNonHammered, 1, width / 2);
            TileObjectData.addAlternate(0);
        }
        TileObjectData.addTile(Type);
    }
}

public abstract class HarborLight(int width, int height, int bulbRow, bool hanging = false)
    : HarborFurniture(width, height, new Color(255, 188, 93), hanging)
{
    protected override void Configure(TileObjectData data)
    {
        Main.tileLighted[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsTorch);
        DustType = DustID.Glass;
        // Both switch positions share the same placement item and drop.
        data.StyleWrapLimit = data.StyleMultiplier = 2;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile t = Main.tile[i, j];
        if (Main.netMode != NetmodeID.Server && t.TileFrameX == Width / 2 * Stride && t.TileFrameY == bulbRow * Stride)
            (r, g, b) = (1f, .76f, .43f);
    }

    public override void HitWire(int i, int j)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        var origin = TileObjectData.TopLeft(i, j);
        int offset = Width * Stride;
        if (Main.tile[i, j].TileFrameX >= offset)
            offset = -offset;
        for (int x = origin.X; x < origin.X + Width; x++)
        for (int y = origin.Y; y < origin.Y + Height; y++)
        {
            Main.tile[x, y].TileFrameX += (short)offset;
            Wiring.SkipWire(x, y);
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendTileSquare(-1, origin.X, origin.Y, Width, Height);
    }
}

public abstract class HarborSeat(int width) : HarborFurniture(width, 2, new Color(81, 167, 167))
{
    protected override void Configure(TileObjectData data)
    {
        TileID.Sets.CanBeSatOnForPlayers[Type] = TileID.Sets.CanBeSatOnForNPCs[Type] = true;
        AdjTiles = [TileID.Chairs];
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsChair);
        if (Width == 1)
        {
            data.StyleWrapLimit = data.StyleMultiplier = 2;
            data.Direction = TileObjectDirection.PlaceLeft;
            TileObjectData.newAlternate.CopyFrom(data);
            TileObjectData.newAlternate.Direction = TileObjectDirection.PlaceRight;
            TileObjectData.addAlternate(1);
        }
    }

    public override void ModifySittingTargetInfo(int i, int j, ref TileRestingInfo info)
    {
        Tile t = Main.tile[i, j];
        info.AnchorTilePosition = new Point(i, j + 1 - t.TileFrameY / Stride);
        if (Width == 1)
            info.TargetDirection = t.TileFrameX == 0 ? -1 : 1;
        else
        {
            info.TargetDirection = info.RestingEntity?.direction ?? 1;
            info.DirectionOffset = 0;
        }
    }

    private static bool InReach(Player player, int i, int j) =>
        player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance);

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) =>
        InReach(settings.player, i, j);

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server || !InReach(Main.LocalPlayer, i, j))
            return false;
        Main.LocalPlayer.GamepadEnableGrappleCooldown();
        Main.LocalPlayer.sitting.SitDown(Main.LocalPlayer, i, j);
        return true;
    }

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        if (!InReach(player, i, j))
            return;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = TileLoader.GetItemDropFromTypeAndStyle(Type);
        player.cursorItemIconReversed = Width == 1 && Main.tile[i, j].TileFrameX == 0;
    }
}
