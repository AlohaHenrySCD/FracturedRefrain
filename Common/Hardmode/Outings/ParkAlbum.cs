using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class ParkAlbum : ModItem
{
    // Page selection is local reading state. Nothing in the world depends on it.
    internal int Page { get; private set; }
    public override string LocalizationCategory => "Outings.Items";
    public override void SetDefaults()
    {
        Item.value = Item.buyPrice(silver: 10);
        Item.width = 24;
        Item.height = 26;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 14;
        Item.rare = ItemRarityID.LightRed;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Book)
        .AddIngredient(ItemID.Glass).AddTile(TileID.WorkBenches).AddCondition(Condition.Hardmode).Register();

    public override bool AltFunctionUse(Player player) => true;
    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && Main.myPlayer == player.whoAmI)
            Page = (Page + (player.altFunctionUse == 2 ? 6 : 1)) % 7;
        return true;
    }
}

public sealed class AlbumDisplay : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || Main.mapFullscreen ||
            Main.LocalPlayer.HeldItem.ModItem is not ParkAlbum) return;
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0)
            layers.Insert(i, new LegacyGameInterfaceLayer("FracturedRefrain: Outing album", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        if (Main.LocalPlayer.dead || Main.playerInventory || Main.LocalPlayer.HeldItem.ModItem is not ParkAlbum book)
            return true;
        int page = book.Page;
        string Read(string key) => Language.GetTextValue(OutingLog.Prefix + key);
        var batch = Main.spriteBatch;
        float width = Math.Min(548, Main.screenWidth - 24);
        Vector2 center = new(Main.screenWidth / 2, Main.screenHeight - 128);
        Utils.DrawInvBG(batch, Utils.CenteredRectangle(center, new Vector2(width, 182)), new Color(19, 37, 59, 238));
        void Line(string value, float y, Color color, float scale = .88f)
        {
            float w = FontAssets.MouseText.Value.MeasureString(value).X;
            Utils.DrawBorderString(batch, value, center + Vector2.UnitY * y, color,
                Math.Min(scale, (width - 28) / Math.Max(w, 1)), .5f, .5f);
        }
        int count = 0;
        for (int i = 0; i < 6; i++)
        {
            Vector2 pos = center + new Vector2((i - 2.5f) * Math.Min(66, width / 6.5f), -24);
            bool ready = OutingLog.Has(i);
            if (ready) count++;
            Color tint = i == page ? Color.Goldenrod : ready ? Color.Teal : Color.DarkSlateGray;
            Utils.DrawInvBG(batch, Utils.CenteredRectangle(pos, new Vector2(42)), tint);
            if (ready)
                batch.Draw(TextureAssets.Tile[ModContent.TileType<WindowBox>()].Value, pos, WindowBox.Panel(i),
                    Color.White, 0, new Vector2(24, 16), .75f, SpriteEffects.None, 0);
            else
                Utils.DrawBorderString(batch, (i + 1).ToString(), pos, Color.White, .9f, .5f, .5f);
        }

        Line(Read("Page" + page) + $"    {count}/6", -64, Color.Wheat, 1f);
        string entry = (OutingLog.Has(page) ? "Note" : "Hint") + page;
        Line(Read(entry), 14, Color.White);
        Line(Read(OutingLog.Has(page) ? "Reward" + page : "Access" + page), 40, Color.LightGreen);
        Line(Read("Flip"), 68, Color.LightBlue, .78f);
        return true;
    }
}
