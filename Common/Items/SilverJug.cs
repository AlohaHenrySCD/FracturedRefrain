using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Content.Items.Tools;

public class SilverJug : ModItem
{
    internal Guid Receipt, World;

    // A sealed jug keeps its original contents but is unusable until its issuing world settles it.
    public override bool CanUseItem(Player player) => Receipt == Guid.Empty;

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        if (Receipt != Guid.Empty)
            tooltips.Add(new TooltipLine(Mod, "Pending", Language.GetTextValue("Mods.FracturedRefrain.SilverJug.Pending")));
    }

    public override void SaveData(TagCompound tag)
    {
        if (Receipt == Guid.Empty)
            return;
        tag["Receipt"] = Receipt.ToString("N");
        tag["World"] = World.ToString("N");
    }

    public override void LoadData(TagCompound tag)
    {
        Guid.TryParse(tag.GetString("Receipt"), out Receipt);
        Guid.TryParse(tag.GetString("World"), out World);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(Receipt != Guid.Empty);
        if (Receipt == Guid.Empty)
            return;
        writer.Write(Receipt.ToByteArray());
        writer.Write(World.ToByteArray());
    }

    public override void NetReceive(BinaryReader reader)
    {
        Receipt = World = Guid.Empty;
        if (!reader.ReadBoolean())
            return;
        Receipt = new Guid(reader.ReadBytes(16));
        World = new Guid(reader.ReadBytes(16));
    }

    public override string Texture => $"Terraria/Images/Item_{ItemID.EmptyBucket}";
    public override string LocalizationCategory => "SilverJug.Items";
    public override Color? GetAlpha(Color lightColor) =>
        lightColor.MultiplyRGB(this is FilledSilverJug ? new Color(246, 194, 255) : new Color(206, 234, 255));

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = 1;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 24;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Blue;
        Item.value = Item.sellPrice(silver: 5);
    }

    public override bool? CanAutoReuseItem(Player player) => false;

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            player.GetModPlayer<SilverJugPlayer>().Use(Item, Main.MouseWorld.ToTileCoordinates());
        return true;
    }

    public override void AddRecipes()
    {
        if (this is FilledSilverJug)
            return;

        foreach (int metal in new[] { ItemID.SilverBar, ItemID.TungstenBar })
            CreateRecipe().AddIngredient(ItemID.EmptyBucket).AddIngredient(metal, 2)
                .AddIngredient(ItemID.Glass, 2).AddTile(TileID.Anvils).Register();
    }

    public override void PostDrawInInventory(SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        // A cold glint on the rim. Starlight travels up the full jug against gravity.
        Texture2D star = TextureAssets.Extra[ExtrasID.SharpTears].Value;
        float phase = Main.GlobalTimeWrappedHourly % 2f * 0.5f;
        Vector2 center = star.Size() / 2f;
        spriteBatch.Draw(star, position + new Vector2(-7, -4) * scale, null,
            new Color(190, 228, 255, 0), 0f, center, 0.18f * scale, SpriteEffects.None, 0f);
        if (this is FilledSilverJug)
        {
            Texture2D glow = TextureAssets.Extra[ExtrasID.ThePerfectGlow].Value;
            spriteBatch.Draw(glow, position - new Vector2(0, 4) * scale, null,
                new Color(156, 58, 222, 0), 0f, glow.Size() / 2f,
                new Vector2(23, 8) * scale / glow.Size(), SpriteEffects.None, 0f);
            spriteBatch.Draw(star, position + new Vector2(2, 5 - 16 * phase) * scale, null,
                new Color(221, 150, 255, 0) * MathF.Sin(MathHelper.Pi * phase),
                0f, center, 0.38f * scale, SpriteEffects.None, 0f);
        }
    }
}

public sealed class FilledSilverJug : SilverJug
{
    public override string Texture => $"Terraria/Images/Item_{ItemID.WaterBucket}";
}
