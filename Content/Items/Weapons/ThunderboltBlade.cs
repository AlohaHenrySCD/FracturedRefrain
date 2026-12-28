using System;
using FracturedRefrain.Common.Players;
using Terraria.DataStructures;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class ThunderboltBlade : ModItem
{
    public override void SetDefaults()
    {
        Item.rare = ItemRarityID.Orange;
        Item.value = Item.sellPrice(gold: 1);
        Item.width = Item.height = 68;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 38;
        Item.knockBack = 5f;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useAnimation = Item.useTime = 28;
        Item.autoReuse = true;
        Item.UseSound = SoundID.Item1;
        Item.shoot = ModContent.ProjectileType<PlayerThunderboltStrike>();
        Item.shootSpeed = 1f;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<AzureLoongPlayer>();
        if (player.whoAmI == Main.myPlayer && state.strikeCooldown == 0)
        {
            // Use Terraria's actual rounded swing duration, including attack speed and prefixes.
            state.strikeCooldown = Math.Max(1, player.itemAnimationMax);
            bool grounded = TryFindGroundStrikePoint(Main.MouseWorld, out Vector2 groundPos);
            if (!grounded && WorldGen.SolidTile(Main.MouseWorld.ToTileCoordinates()))
                return false;
            Projectile.NewProjectile(source, grounded ? groundPos : Main.MouseWorld, Vector2.Zero,
                type, damage, knockback, player.whoAmI, grounded ? 0 : 1);
        }
        return false;
    }

    private static bool TryFindGroundStrikePoint(Vector2 cursor, out Vector2 groundPos)
    {
        int tileX = Math.Clamp((int)(cursor.X / 16f), 2, Main.maxTilesX - 3);
        int startY = Math.Clamp((int)(cursor.Y / 16f), 2, Main.maxTilesY - 3);

        // If cursor is inside solid terrain, step upward to find the top surface (Starfury-like ground strike).
        if (WorldGen.SolidTile(tileX, startY))
        {
            for (int up = 0; up < 16 && startY > 2; up++)
            {
                if (!WorldGen.SolidTile(tileX, startY - 1))
                {
                    groundPos = new Vector2(cursor.X, startY * 16f);
                    return true;
                }
                startY--;
            }
            groundPos = default;
            return false;
        }

        // Otherwise scan downward to land on the first solid ground or platform tile.
        int maxY = Math.Min(Main.maxTilesY - 3, startY + 42);
        for (int y = startY; y <= maxY; y++)
        {
            Tile tile = Framing.GetTileSafely(tileX, y);
            if (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType]))
            {
                groundPos = new Vector2(cursor.X, y * 16f);
                return true;
            }
        }

        groundPos = default;
        return false;
    }
}
