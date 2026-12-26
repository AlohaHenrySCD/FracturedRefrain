using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class PaperFox : ModItem
{
    public override string Texture => ForestGarden.Art + Name;
    public override string LocalizationCategory => "ForestGarden.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.rare = ItemRarityID.Yellow;
        Item.useStyle = ItemUseStyleID.Swing;
        Item.useTime = Item.useAnimation = 22;
        Item.noMelee = Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<PaperFoxChase>();
        Item.shootSpeed = 7f;
        Item.UseSound = SoundID.Item1;
    }

    public override bool CanUseItem(Player player) => player.ownedProjectileCounts[Item.shoot] == 0;

    public override void ModifyShootStats(Player player, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback)
    {
        position = player.Center;
        velocity = new Vector2(player.direction * 6, -5);
    }
}

// Now the owner gets to be the lookout. The toy steals closer whenever they turn away.
public sealed class PaperFoxChase : ModProjectile
{
    public override string Texture => ForestGarden.Art + Name;
    public override string LocalizationCategory => "ForestGarden.Projectiles";
    private int Age => (int)Projectile.ai[0];
    private bool Frozen => Projectile.ai[1] != 0;

    public override void SetStaticDefaults() => Main.projFrames[Type] = 5;
    public override void SetDefaults()
    {
        Projectile.width = 30;
        Projectile.height = 26;
        Projectile.aiStyle = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 720;
    }

    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;

    public override void AI()
    {
        Player p = Main.player[Projectile.owner];
        if (!p.active || p.dead)
        {
            Projectile.Kill();
            return;
        }
        if (Age < 0)
        {
            if (Main.netMode != NetmodeID.Server && ++Projectile.localAI[0] == 1)
                SoundEngine.PlaySound(SoundID.Item4 with { Pitch = .5f }, Projectile.Center);
            if (++Projectile.ai[0] >= 0)
                Projectile.Kill();
            return;
        }

        if (++Projectile.ai[0] <= 28)
        {
            Projectile.velocity.Y += .34f;
            Projectile.spriteDirection = Math.Sign(Projectile.velocity.X);
            Projectile.rotation += Projectile.spriteDirection * MathHelper.TwoPi / 28;
            return;
        }

        Vector2 gap = p.Center - Projectile.Center;
        if (Projectile.owner == Main.myPlayer)
        {
            if (gap.LengthSquared() < 24 * 24 || Age >= 650)
            {
                Projectile.ai[0] = -48;
                Projectile.velocity = Vector2.Zero;
                Projectile.netUpdate = true;
                return;
            }
            bool watching = gap.X * p.direction < 0;
            if (watching != Frozen)
            {
                Projectile.ai[1] = watching ? 1 : 0;
                Projectile.netUpdate = true;
            }
        }
        Projectile.rotation = 0;
        Projectile.spriteDirection = gap.X > 0 ? 1 : -1;
        Projectile.velocity = Frozen ? Vector2.Zero : gap.SafeNormalize(Vector2.Zero) * 7f;
        Projectile.frame = Frozen ? 1 : 2 + Age / 5 % 3;
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Projectile.Center, .75f, .46f, .32f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Age < 0)
        {
            var art = ModContent.Request<Texture2D>(ForestGarden.Art + "PaperMoth").Value;
            float t = 1 + Age / 48f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathHelper.PiOver4 + t;
                Vector2 at = Projectile.Center + angle.ToRotationVector2() * (12 + t * 83) - Vector2.UnitY * t * 55;
                Main.EntitySpriteDraw(art, at - Main.screenPosition, art.Frame(1, 4, 0, (48 + Age) / 4 % 4),
                    (i % 2 == 0 ? Color.PeachPuff : Color.Pink) * (1 - t), angle, new Vector2(12, 10),
                    1, SpriteEffects.None);
            }
        }
        else
        {
            var art = TextureAssets.Projectile[Type].Value;
            Main.EntitySpriteDraw(art, Projectile.Center - Main.screenPosition,
                art.Frame(1, 5, 0, Projectile.frame), Color.White, Projectile.rotation, new Vector2(24, 20),
                1, Projectile.spriteDirection == 1 ? SpriteEffects.None : SpriteEffects.FlipHorizontally);
        }
        return false;
    }
}
