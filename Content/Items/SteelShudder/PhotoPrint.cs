using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.SteelShudder;
using Terraria;
using Terraria.GameContent.Tile_Entities;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Content.Items.SteelShudder;

internal sealed class PhotoPrint : CityItem
{
    internal Photo Picture;

    public override void Load()
    {
        On_TEItemFrame.FitsItemFrame += Fits;
        On_TEItemFrame.TryPlacing += Place;
    }

    public override void Unload()
    {
        On_TEItemFrame.FitsItemFrame -= Fits;
        On_TEItemFrame.TryPlacing -= Place;
    }

    // The client consumes the item immediately after sending 89. Reject before that,
    // and also guard the server entry point which bypasses FitsItemFrame.
    internal static bool Fits(On_TEItemFrame.orig_FitsItemFrame orig, Item item) =>
        item.ModItem is not PhotoPrint && orig(item);

    internal static void Place(On_TEItemFrame.orig_TryPlacing orig, int x, int y, Item item, int stack)
    {
        if (item.ModItem is not PhotoPrint) orig(x, y, item, stack);
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.maxStack = 1;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useAnimation = Item.useTime = 20;
        Item.rare = ItemRarityID.Blue;
    }

    internal static Item Create(Photo picture)
    {
        Item item = ModContent.GetInstance<PhotoPrint>().Item.Clone();
        item.stack = 1;
        ((PhotoPrint)item.ModItem).Picture = picture.Copy();
        return item;
    }

    public override ModItem Clone(Item newEntity)
    {
        var result = (PhotoPrint)base.Clone(newEntity);
        result.Picture = Picture.Copy();
        return result;
    }

    public override void SaveData(TagCompound tag) => Picture.Save(tag);
    public override void LoadData(TagCompound tag) => Picture = Photo.Load(tag);
    public override void NetSend(BinaryWriter writer) => Picture.Write(writer, true);
    public override void NetReceive(BinaryReader reader) => Picture = Photo.Read(reader, true);

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Picture.Valid)
            tooltips.Add(new TooltipLine(Mod, "PhotoId", $"#{Picture.PhotoId:X16}"));
    }

    public override bool CanUseItem(Player player) => Picture.Valid && player.selectedItem < 50 && !SteelNetwork.Hanging;

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            SteelNetwork.Hang(player, Picture.PhotoId, Player.tileTargetX - 2, Player.tileTargetY - 2);
        return true;
    }
}
