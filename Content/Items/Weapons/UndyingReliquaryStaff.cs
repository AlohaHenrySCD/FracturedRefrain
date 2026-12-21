using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Buffs;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class UndyingReliquaryStaff : ModItem
{
    public override void SetStaticDefaults()
    {
        Item.staff[Type] = true;
        ItemID.Sets.StaffMinionSlotsRequired[Type] = 1;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 62;
        Item.DamageType = DamageClass.Summon;
        Item.damage = 215;
        Item.knockBack = 3;
        Item.mana = 10;
        Item.useTime = Item.useAnimation = 16;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.noMelee = true;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 20);
        Item.UseSound = SoundID.Item44;
        Item.buffType = ModContent.BuffType<UndyingReliquaryBuff>();
        Item.shoot = ModContent.ProjectileType<UndyingMiniWyrm>();
        Item.shootSpeed = 1;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult = 0f;
    }

    public override bool CanUseItem(Player player)
    {
        if (player.altFunctionUse == 2)
            return player.GetModPlayer<TriadSoulCorePlayer>().ReliquaryCooldown == 0 &&
                player.ownedProjectileCounts[Item.shoot] > 0;

        // Do not let vanilla's slot replacement evict the casket to summon a fresh wyrm.
        float occupied = 0;
        bool locked = false;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || !p.minion)
                continue;
            occupied += p.minionSlots;
            locked |= p.type == Item.shoot && p.ai[1] > 0;
        }
        return !locked || occupied + 1 <= player.maxMinions;
    }

    // Run once before vanilla applies item time and targets the cursor.
    public override void UseStyle(Player player, Rectangle heldItemFrame)
    {
        if (player.whoAmI != Main.myPlayer || player.altFunctionUse != 2 || !player.ItemAnimationJustStarted)
            return;
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        if (state.ReliquaryCooldown != 0)
            return;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.type != Item.shoot || p.owner != player.whoAmI || p.ai[1] != 0)
                continue;
            p.ai[1] = UndyingMiniWyrm.SealTime;
            p.velocity = Vector2.Zero;
            p.netUpdate = true;
            state.ReliquaryCooldown = 300;
            return;
        }
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.altFunctionUse != 2)
        {
            // Vanilla has already freed any required slots before Shoot.
            Span<int> counts = stackalloc int[3] { 0, 0, 0 };
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.owner == player.whoAmI && p.type == type && (uint)p.ai[0] < 3)
                    counts[(int)p.ai[0]]++;
            int soul = counts[1] < counts[0] ? 1 : 0;
            if (counts[2] < counts[soul])
                soul = 2;
            player.AddBuff(Item.buffType, 2);
            Projectile.NewProjectile(source, Main.MouseWorld, Vector2.Zero, type, damage,
                knockback, player.whoAmI, soul);
        }
        return false;
    }
}
