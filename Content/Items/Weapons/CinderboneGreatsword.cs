using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class CinderboneGreatsword : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 80;
        Item.DamageType = DamageClass.Melee;
        Item.damage = 235;
        Item.knockBack = 7;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 21;
        Item.autoReuse = Item.noUseGraphic = Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item1;
        Item.shoot = ModContent.ProjectileType<CinderboneSwingProj>();
        Item.shootSpeed = 19;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        return player.ownedProjectileCounts[Item.shoot] == 0 &&
            (player.altFunctionUse != 2 || state.Fangs == 3 && state.LungeCooldown == 0);
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        bool lunge = player.altFunctionUse == 2;
        int step = lunge ? 3 : state.Combo;
        Vector2 dir = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        if (lunge)
        {
            state.Fangs = 0;
            state.LungeCooldown = 150;
            state.ContactGrace = 7;
            player.velocity = dir * 29;
        }
        else
        {
            state.Combo = (step + 1) % 3;
            if (step == 0 && !(dir.X > 0 ? player.controlLeft : player.controlRight))
                player.velocity.X += dir.X * 4;
        }

        int frames = System.Math.Max(8, player.itemAnimationMax);
        if (step == 2)
            frames = frames * 3 / 2;
        Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero, type,
            (int)(damage * (step == 3 ? 2.8f : step == 2 ? 2.1f : 1f)),
            knockback, player.whoAmI, step, dir.ToRotation(), frames * 4);
        return false;
    }
}
