using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class KeeperLantern : ModItem
{
    internal const string Art = "FracturedRefrain/Common/Hardmode/Outings/Equipment/KeeperLantern";
    public override string Texture => Art;
    public override string LocalizationCategory => "TrailTools.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 20;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Yellow;
        Item.UseSound = SoundID.Item2;
        Item.value = Item.sellPrice(gold: 5);
        Item.buffType = ModContent.BuffType<KeeperGlow>();
        Item.shoot = ModContent.ProjectileType<KeeperLight>();
    }

    public override void UseStyle(Player player, Rectangle heldItemFrame)
    {
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer && player.itemTime == 0)
            player.AddBuff(Item.buffType, 3600);
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient<PrismClip>()
        .AddIngredient<ReturnSpool>().AddIngredient<ReversibleSign>().AddIngredient(ItemID.ChlorophyteBar, 3)
        .AddCondition(OutingLog.Stamp(6)).AddCondition(Condition.DownedPlantera).AddTile(TileID.MythrilAnvil).Register();
}

public sealed class KeeperGlow : ModBuff
{
    public override string Texture => KeeperLantern.Art;
    public override string LocalizationCategory => "TrailTools.Buffs";
    public override void SetStaticDefaults()
    {
        Main.lightPet[Type] = Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        bool spawned = false;
        player.BuffHandle_SpawnPetIfNeededAndSetTime(buffIndex, ref spawned, ModContent.ProjectileType<KeeperLight>());
    }
}

public sealed class KeeperLight : ModProjectile
{
    public override string Texture => KeeperLantern.Art;
    public override string LocalizationCategory => "TrailTools.Projectiles";
    public override void SetStaticDefaults() => Main.projPet[Type] = ProjectileID.Sets.LightPet[Type] = true;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.timeLeft = 120;
    }

    public override bool? CanDamage() => false;
    public override Color? GetAlpha(Color lightColor) => Color.White;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
        {
            Projectile.active = false;
            return;
        }
        if (owner.dead || !owner.HasBuff<KeeperGlow>()) return;
        Projectile.timeLeft = 2;
        Vector2 goal = owner.Center + new Vector2(owner.direction * 54, -52 + 6 * MathF.Sin(++Projectile.localAI[0] * .05f));
        if (Projectile.DistanceSQ(goal) > 960 * 960)
        {
            Projectile.Center = goal;
            if (Main.myPlayer == Projectile.owner) Projectile.netUpdate = true;
        }
        Projectile.velocity = (goal - Projectile.Center) * .16f;
        if (Main.netMode == NetmodeID.Server) return;

        Lighting.AddLight(Projectile.Center, 1.45f, 1.1f, .65f);
        Lighting.AddLight(owner.Center, 1f, .76f, .46f);
        if (owner.whoAmI != Main.myPlayer) return;
        Point center = owner.Center.ToTileCoordinates();
        for (int dx = -18; dx <= 18; dx++)
        for (int dy = -18; dy <= 18; dy++)
        {
            int x = center.X + dx, y = center.Y + dy;
            if (dx * dx + dy * dy > 324 || !WorldGen.InWorld(x, y, 3)) continue;
            Tile tile = Main.tile[x, y];
            if (tile.HasTile && (Main.tileContainer[tile.TileType] || TileID.Sets.Ore[tile.TileType]))
                Lighting.AddLight(x, y, .9f, .65f, .32f);
            else if (!tile.HasTile && x % 3 == 0 && WorldGen.SolidTile(x, y + 1) &&
                !Main.tile[x, y - 1].HasTile && !Main.tile[x, y - 2].HasTile)
                Lighting.AddLight(x, y, .18f, .36f, .38f);
        }
    }
}
