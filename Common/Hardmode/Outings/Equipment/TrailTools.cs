using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

public abstract class TrailTool : ModItem
{
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Outings/Equipment/{Name}";
    public override string LocalizationCategory => "TrailTools.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.rare = ItemRarityID.LightRed;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 24;
        Item.noMelee = true;
    }

    protected Recipe Copy(int stamp) =>
        CreateRecipe().AddTile(TileID.Anvils).AddCondition(OutingLog.Stamp(stamp));

    public override bool AltFunctionUse(Player player) => true;

    public sealed override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer && player.ItemTimeIsZero)
            Use(player, player.altFunctionUse == 2);
        return true;
    }

    protected abstract void Use(Player player, bool alternate);

    internal static void Tell(Player p, string key, params object[] args)
    {
        if (Main.netMode != NetmodeID.Server)
            CombatText.NewText(p.Hitbox, Color.Wheat, Language.GetTextValue("Mods.FracturedRefrain.TrailTools." + key, args));
    }

    internal static bool Allied(Player a, Player b) =>
        a == b || (!a.hostile && !b.hostile) || (a.team != 0 && a.team == b.team);
}

public sealed class PrismClip : TrailTool
{
    public override void AddRecipes() => Copy(0).AddIngredient(ItemID.Lens)
        .AddIngredient(ItemID.Glass, 6).AddIngredient(ItemID.SoulofLight, 2).Register();

    public override bool AltFunctionUse(Player player) => false;
    public override void HoldItem(Player player) => Preview(player, 48);
    protected override void Use(Player player, bool alternate) => Survey(player, 48);

    internal static void Preview(Player player, int range)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer &&
            Find(player, range, out Vector2 room, out bool floor))
            Lighting.AddLight(room, floor ? new Vector3(.25f, .85f, .75f) : new Vector3(.95f, .58f, .2f));
    }

    internal static void Survey(Player player, int range)
    {
        if (!Find(player, range, out Vector2 room, out bool floor))
        {
            Tell(player, "NoRoom");
            return;
        }
        Tell(player, floor ? "Landing" : "Drop", (int)MathF.Round(player.Distance(room) / 16));
        TrailGuide.Survey(player, room, floor);
    }

    private static bool Find(Player player, int range, out Vector2 room, out bool floor)
    {
        room = default;
        floor = false;
        Vector2 step = (Main.MouseWorld - player.Center).SafeNormalize(Vector2.UnitX * player.direction) * 8;
        bool wall = false;
        Point previous = player.Center.ToTileCoordinates();
        for (int i = 1; i <= range * 2; i++)
        {
            Point tile = (player.Center + step * i).ToTileCoordinates();
            if (tile == previous) continue;
            previous = tile;
            if (!WorldGen.InWorld(tile.X, tile.Y, 4)) break;
            if (Solid(Main.tile[tile.X, tile.Y]))
            {
                wall = true;
                continue;
            }
            if (!wall) continue;

            // Check both ways to fit a two-tile-wide player around the ray.
            for (int x = tile.X - 1; x <= tile.X; x++)
            {
                if (!Dry(x, tile.Y)) continue;
                room = new Vector2((x + 1) * 16, tile.Y * 16 + 8);
                floor = WorldGen.SolidTile(x, tile.Y + 2) && WorldGen.SolidTile(x + 1, tile.Y + 2);
                return true;
            }
        }
        return false;
    }

    private static bool Solid(Tile tile) =>
        tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType];

    private static bool Dry(int left, int y)
    {
        for (int i = left; i <= left + 1; i++)
            for (int j = y - 1; j <= y + 1; j++)
                if (Solid(Main.tile[i, j]) || Main.tile[i, j].LiquidAmount > 0)
                    return false;
        return true;
    }
}

public sealed class ReturnSpool : TrailTool
{
    public override void AddRecipes() => Copy(4).AddIngredient(ItemID.Silk, 3)
        .AddIngredient(ItemID.IceBlock, 10).AddIngredient(ItemID.Wire, 4).Register();

    protected override void Use(Player player, bool alternate) =>
        ModContent.GetInstance<TrailRoute>().Toggle(player, alternate && player.controlDown);
}

public sealed class ReversibleSign : TrailTool
{
    public override void AddRecipes() => Copy(3).AddIngredient(ItemID.Sign)
        .AddIngredient(ItemID.Glass, 4).AddIngredient(ItemID.Wire, 2).Register();

    protected override void Use(Player player, bool alternate) => TrailSign.PlaceOrFlip(player);
}

public sealed class KeeperLantern : TrailTool
{
    public override void AddRecipes() => CreateRecipe().AddIngredient<PrismClip>()
        .AddIngredient<ReturnSpool>().AddIngredient<ReversibleSign>().AddIngredient(ItemID.ChlorophyteBar, 3)
        .AddCondition(OutingLog.Stamp(6)).AddCondition(Condition.DownedPlantera).AddTile(TileID.MythrilAnvil).Register();

    public override void HoldItem(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.dead || !Allied(player, Main.LocalPlayer)) return;
        PrismClip.Preview(player, 64);
        foreach (Player ally in Main.ActivePlayers)
            if (!ally.dead && !ally.ghost && Allied(player, ally) && player.WithinRange(ally.Center, 320))
                Lighting.AddLight(ally.Center, 1f, .83f, .51f);
    }

    protected override void Use(Player player, bool alternate)
    {
        if (alternate) ModContent.GetInstance<TrailRoute>().Toggle(player, player.controlDown);
        else if (player.controlDown) TrailSign.PlaceOrFlip(player);
        else PrismClip.Survey(player, 64);
    }
}
