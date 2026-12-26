using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class OrchardWhistle : ModItem
{
    public override string Texture => "FracturedRefrain/Common/CursedForest/Story/OrchardWhistle";
    public override string LocalizationCategory => "ForestChimes.Items";

    public override void SetDefaults()
    {
        Item.DefaultToVanitypet(ModContent.ProjectileType<OrchardOwl>(), ModContent.BuffType<OrchardOwlBuff>());
        Item.width = Item.height = 28;
        Item.rare = ItemRarityID.Yellow;
        Item.UseSound = SoundID.Item35;
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI == Main.myPlayer)
            player.AddBuff(Item.buffType, 2);
        return false;
    }
}

public sealed class OrchardOwlBuff : ModBuff
{
    public override string Texture => "FracturedRefrain/Common/CursedForest/Story/OrchardOwlBuff";
    public override string LocalizationCategory => "ForestChimes.Buffs";

    public override void SetStaticDefaults() => Main.vanityPet[Type] = Main.buffNoTimeDisplay[Type] = true;

    public override void Update(Player player, ref int buffIndex)
    {
        player.buffTime[buffIndex] = 18000;
        int type = ModContent.ProjectileType<OrchardOwl>();
        if (player.whoAmI == Main.myPlayer && !player.dead && player.ownedProjectileCounts[type] == 0)
            Projectile.NewProjectile(player.GetSource_Buff(buffIndex), player.Center, Vector2.Zero, type, 0, 0, player.whoAmI);
    }
}

public sealed class OrchardOwl : ModProjectile
{
    public override string Texture => "FracturedRefrain/Common/CursedForest/Story/OrchardOwl";
    public override string LocalizationCategory => "ForestChimes.Projectiles";

    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        Main.projFrames[Type] = 6;
    }

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 52;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.aiStyle = -1;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || !player.HasBuff<OrchardOwlBuff>())
            return;
        Projectile.timeLeft = 2;
        // The owl folds its wings and dozes on the owner's head after a quiet pause.
        bool still = player.velocity.LengthSquared() < .05f && !player.mount.Active && player.gravDir > 0;
        int rest = still ? ++Projectile.frameCounter : (Projectile.frameCounter = 0);
        float time = ++Projectile.localAI[0] * .066f;
        bool perch = rest > 115;
        Vector2 target = perch ? player.Top - new Vector2(0, 25) :
            player.Center + new Vector2(-player.direction * 55, -44 + MathF.Sin(time) * 7);
        if (!Projectile.WithinRange(target, 1400) && Projectile.owner == Main.myPlayer)
        {
            Projectile.Center = target;
            Projectile.netUpdate = true;
        }
        Vector2 gap = target - Projectile.Center;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, gap * .14f + player.velocity * .65f, .23f);
        Projectile.spriteDirection = gap.X > 6 ? 1 : gap.X < -6 ? -1 : player.direction;
        bool landed = perch && gap.LengthSquared() < 5;
        Projectile.rotation = landed ? 0 : Math.Clamp(Projectile.velocity.X * .025f, -.32f, .32f);
        Projectile.frame = landed ? rest > 290 || rest % 120 < 8 ? 5 : 4 : (int)(Projectile.localAI[0] / 6) % 4;
    }
}
