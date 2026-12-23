using System.IO;
using System.Linq;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.SteelShudder;
using FracturedRefrain.Content.Tiles.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.SteelShudder;

internal enum HangResult : byte { Success, Invalid, Full }

internal sealed class PhotoFrameEntity : ModTileEntity
{
    internal const int Limit = 128, Width = 6, Height = 4;
    internal Photo Picture;
    internal ulong RequestedUntil;

    public override void SaveData(TagCompound tag) => Picture.Save(tag);
    public override void LoadData(TagCompound tag) => Picture = Photo.Load(tag);
    public override void NetSend(BinaryWriter writer) => Picture.Write(writer, false);
    public override void NetReceive(BinaryReader reader)
    {
        Picture = Photo.Read(reader, false);
        RequestedUntil = 0;
    }

    // Only SteelHang creates frames. Vanilla placement request 87 has no photograph.
    public override void NetPlaceEntityAttempt(int i, int j) { }

    internal static bool InBounds(int x, int y) => WorldGen.InWorld(x, y, 5) &&
        WorldGen.InWorld(x + Width - 1, y + Height - 1, 5);

    public override bool IsTileValidForEntity(int x, int y)
    {
        if (!InBounds(x, y)) return false;
        Tile tile = Main.tile[x, y];
        return tile.HasTile && tile.TileType == ModContent.TileType<PhotoFrameTile>() &&
            tile.TileFrameX == 0 && tile.TileFrameY == 0;
    }

    internal static PhotoFrameEntity At(int x, int y) =>
        ByPosition.TryGetValue(new Point16(x, y), out TileEntity value) ? value as PhotoFrameEntity : null;

    internal static HangResult Hang(Player player, int slot, int x, int y, ulong id)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !InBounds(x, y) ||
            !SteelNetwork.Holding(player, slot) || player.inventory[slot].ModItem is not PhotoPrint print ||
            !print.Picture.Valid || print.Picture.PhotoId != id ||
            !player.IsInTileInteractionRange(x + 2, y + 2, TileReachCheckSettings.Simple))
            return HangResult.Invalid;
        int count = 0;
        foreach (var frame in ByID.Values.OfType<PhotoFrameEntity>())
        {
            if (frame.Picture.PhotoId == id) return HangResult.Invalid;
            count++;
        }
        if (count >= Limit) return HangResult.Full;

        var area = new Rectangle(x, y, Width, Height);
        foreach (var kind in SkyAiLayout.Kinds)
            if (SkyAiWorldSystem.TryGetCenter(kind, out var center) && SkyAiLayout.Protection(center).Intersects(area))
                return HangResult.Invalid;
        int type = ModContent.TileType<PhotoFrameTile>();
        for (int i = x; i < x + Width; i++)
        for (int j = y; j < y + Height; j++)
        {
            Tile tile = Main.tile[i, j];
            // GlobalTile covers Steel, Harbor and Grove. Also exclude empty cells in
            // archive and arcade structures where only some vanilla items are blocked.
            if (tile.HasTile || tile.WallType == WallID.None || ByPosition.ContainsKey(new Point16(i, j)) ||
                !TileLoader.CanPlace(i, j, type) ||
                GrandLibraryWorldSystem.HasLibrary && (GrandLibraryWorldSystem.SurfaceBounds.Contains(i, j) ||
                    GrandLibraryWorldSystem.InVault(new Point(i, j))))
                return HangResult.Invalid;
        }

        if (!TileObject.CanPlace(x + 2, y + 2, type, 0, 1, out TileObject placement) ||
            !TileObject.Place(placement))
            return HangResult.Invalid;
        int entityId = ModContent.GetInstance<PhotoFrameEntity>().Place(x, y);
        ((PhotoFrameEntity)ByID[entityId]).Picture = print.Picture.Copy();
        player.inventory[slot].TurnToAir();
        if (Main.netMode == NetmodeID.Server)
        {
            // The owner already escrowed the print and may have filled the vacant slot.
            NetMessage.SendData(MessageID.SyncEquipment, -1, player.whoAmI, number: player.whoAmI, number2: slot);
            NetMessage.SendTileSquare(-1, x, y, Width, Height);
            NetMessage.SendData(MessageID.TileEntitySharing, number: entityId, number2: x, number3: y);
        }
        return HangResult.Success;
    }

    internal static void Remove(int x, int y)
    {
        if (At(x, y) is not { } frame) return;
        frame.Kill(x, y);
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TileEntitySharing, number: frame.ID, number2: x, number3: y);
        if (frame.Picture.Valid)
            Item.NewItem(new EntitySource_TileBreak(x, y), new Rectangle(x * 16, y * 16, Width * 16, Height * 16),
                PhotoPrint.Create(frame.Picture));
    }
}
