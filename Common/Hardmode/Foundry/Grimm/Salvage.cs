using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed class Salvage : ModSystem
{
    private const int Delay = 60 * 60;
    private static int next, ticks;

    public override void ClearWorld() => next = ticks = 0;
    public override void SaveWorldData(TagCompound tag)
    {
        if (next > 0) tag["ScrapQueue"] = next;
        if (ticks > 0) tag["ScrapDelay"] = ticks;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        next = Math.Clamp(tag.GetInt("ScrapQueue"), 0, 4);
        ticks = Math.Clamp(tag.GetInt("ScrapDelay"), 0, Delay);
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && ticks > 0)
            ticks--;
    }

    // Workshop.Operate checks the working scrap station, exact tile, reach and power.
    internal static void Collect(Player p)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (ticks > 0)
        {
            const string key = "Mods.FracturedRefrain.Grimm.Sorting";
            int seconds = (ticks + 59) / 60;
            if (Main.netMode == NetmodeID.Server)
                ChatHelper.SendChatMessageToClient(NetworkText.FromKey(key, seconds), Color.Wheat, p.whoAmI);
            else
                Main.NewText(Language.GetTextValue(key, seconds), Color.Wheat);
            return;
        }

        int item = next switch
        {
            0 => ModContent.ItemType<ReverseJetpack>(),
            1 => ModContent.ItemType<StuckFlashlight>(),
            2 => ModContent.ItemType<OvertimeCoffee>(),
            3 => ModContent.ItemType<RejectedBomb>(),
            _ => ModContent.ItemType<MinersGel>()
        };
        int count = next switch { 2 => 5, 3 => 20, _ => 1 };
        ticks = Delay;
        next = (next + 1) % 5;
        Item.NewItem(p.GetSource_Misc("FoundryScrap"), p.Hitbox, item, count);
    }
}

public sealed class ReverseJetpack : FoundryGear
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.value = 0;
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        if (!player.controlDown || !player.controlJump || player.mount.Active)
            return;
        player.noFallDmg = true;
        player.maxFallSpeed = Math.Max(player.maxFallSpeed, 18f);
        if (Main.netMode != NetmodeID.Server && player.whoAmI == Main.myPlayer)
            player.velocity.Y = 18f * player.gravDir;
    }
}

public abstract class Scrap : ModItem
{
    public override string LocalizationCategory => "Grimm.Items";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Grimm/{Name}";
    public override void SetDefaults()
    {
        Item.width = Item.height = 20;
        Item.rare = ItemRarityID.Orange;
        Item.value = 0;
    }
}

public sealed class StuckFlashlight : Scrap
{
    public override void UpdateInventory(Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return;
        for (int i = 0; i < 6; i++)
            Lighting.AddLight(player.Center + new Vector2(player.direction * i * 16, -6), 1f, .95f, .68f);
    }
}

public sealed class OvertimeCoffee : Scrap
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.useStyle = ItemUseStyleID.DrinkLiquid;
        Item.useTime = Item.useAnimation = 17;
        Item.UseSound = SoundID.Item3;
        Item.consumable = true;
        Item.maxStack = Item.CommonMaxStack;
        Item.buffType = ModContent.BuffType<DoubleShift>();
        Item.buffTime = 3600;
    }
}

public sealed class DoubleShift : ModBuff
{
    public override string LocalizationCategory => "Grimm.Buffs";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Grimm/{Name}";

    public override void Update(Player player, ref int buffIndex)
    {
        player.moveSpeed += .25f;
        player.pickSpeed -= .2f;
        player.statDefense -= 10;
    }
}

public sealed class RejectedBomb : Scrap
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 21;
        Item.noUseGraphic = true;
        Item.noMelee = true;
        Item.consumable = true;
        Item.maxStack = Item.CommonMaxStack;
        Item.shoot = ModContent.ProjectileType<PartyDud>();
        Item.shootSpeed = 8;
        Item.UseSound = SoundID.Item1;
    }
}

public sealed class PartyDud : ModProjectile
{
    public override string LocalizationCategory => "Grimm.Projectiles";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Grimm/{Name}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.timeLeft = 90;
    }

    public override void AI()
    {
        Projectile.velocity.Y = Math.Min(12, Projectile.velocity.Y + .26f);
        Projectile.rotation += Projectile.velocity.X * .07f;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.velocity.X *= .8f;
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        SoundEngine.PlaySound(SoundID.Duck, Projectile.Center);
        for (int i = 0; i < 12; i++)
            Dust.NewDust(Projectile.position, 16, 16, DustID.Confetti_Pink, 0, -3);
    }
}

public sealed class MinersGel : Scrap
{
    public override void SetDefaults()
    {
        Item.DefaultToVanitypet(ModContent.ProjectileType<MiningSlime>(), ModContent.BuffType<SlimeOnDuty>());
        base.SetDefaults();
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        player.AddBuff(Item.buffType, 2);
        return false;
    }
}

public sealed class SlimeOnDuty : ModBuff
{
    public override string LocalizationCategory => "Grimm.Buffs";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Grimm/{Name}";

    public override void SetStaticDefaults() => Main.buffNoTimeDisplay[Type] = Main.vanityPet[Type] = true;

    public override void Update(Player player, ref int buffIndex)
    {
        bool unused = false;
        player.BuffHandle_SpawnPetIfNeededAndSetTime(buffIndex, ref unused, ModContent.ProjectileType<MiningSlime>());
    }
}

public sealed class MiningSlime : ModProjectile
{
    private static Asset<Texture2D> miningPick;

    public override void Load()
    {
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            miningPick = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Foundry/Grimm/MiningPick");
    }

    public override void Unload() => miningPick = null;

    public override string LocalizationCategory => "Grimm.Projectiles";
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Foundry/Grimm/{Name}";

    public override void SetStaticDefaults() => Main.projPet[Type] = true;

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 18;
        Projectile.timeLeft = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void AI()
    {
        Player p = Main.player[Projectile.owner];
        if (!p.active || p.dead || !p.HasBuff<SlimeOnDuty>())
            return;
        Projectile.timeLeft = 2;
        Projectile.spriteDirection = p.direction;
        Projectile.ai[0] = (Projectile.ai[0] + 1) % 48;
        float hop = MathF.Sin(Projectile.ai[0] * MathHelper.Pi / 48);
        Vector2 goal = p.Bottom + new Vector2(-32 * p.direction, -10 - 20 * hop);
        if (Projectile.owner == Main.myPlayer && Projectile.Distance(goal) > 1000)
        {
            Projectile.Center = goal;
            Projectile.netUpdate = true;
        }
        Projectile.velocity = (goal - Projectile.Center) * .18f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        int facing = Projectile.spriteDirection;
        SpriteEffects flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 center = Projectile.Center - Main.screenPosition;
        var body = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(body, center, null, lightColor, 0f, body.Size() * .5f, 1f, flip);

        var pick = miningPick.Value;
        float swing = MathF.Cos(Projectile.ai[0] * MathHelper.TwoPi / 48);
        Main.EntitySpriteDraw(pick, center + new Vector2(8 * facing, 0), null, lightColor, swing * facing,
            new Vector2(facing > 0 ? 0 : pick.Width, pick.Height), 1f, flip);
        return false;
    }
}
