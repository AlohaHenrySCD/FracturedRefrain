using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class FurnaceBellows : ForgeWeapon
{
    public override int Index => 2;

    public override void SetDefaults()
    {
        Configure(DamageClass.Magic, 29, 7, ModContent.ProjectileType<BellowsFlame>(), 13f);
        Item.mana = 5;
        Item.UseSound = SoundID.Item34;
    }

    public override float UseSpeedMultiplier(Player player) => player.altFunctionUse == 2 ? .2f : 1f;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
            mult *= 4;
        if (Refit == 3)
            mult *= .8f;
    }

    public override bool CanUseItem(Player player) =>
        player.ownedProjectileCounts[ModContent.ProjectileType<BellowsIntake>()] == 0;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (Refit == 1)
            velocity *= 1.4f;
        if (player.altFunctionUse == 2)
            type = ModContent.ProjectileType<BellowsIntake>();
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, Refit);
    }
}

public sealed class BellowsIntake : ForgeShot
{
    public override void SetDefaults()
    {
        SetShot(DamageClass.Magic, 12, 32, -1);
        Projectile.tileCollide = false;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var wind = TextureAssets.Projectile[Type].Value;
        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        // Draw at the point the enemies are pulled toward, facing back into the nozzle.
        Vector2 focus = Projectile.Center + aim * PullDistance;
        float charge = MathHelper.Clamp((32 - Projectile.timeLeft) / 26f, 0f, 1f);
        float release = MathHelper.Clamp((11 - Projectile.timeLeft) / 5f, 0f, 1f);
        float range = Projectile.ai[0] == 1 ? 410f : 300f;
        Color tint = Color.Lerp(ForgeColors.Air, ForgeColors.Gold, charge * charge);
        WeaponLight.Glow(focus, 88 - charge * 32, tint, .16f + charge * .3f);
        for (int i = 0; i < 8; ++i)
        {
            float phase = (charge * (1.35f + i * .12f) + i * .37f) % 1f;
            float inward = phase * phase;
            Vector2 source = Projectile.Center + aim.RotatedBy((i - 3.5f) * .16f) * range;
            Vector2 head = Vector2.Lerp(source, focus, inward);
            Vector2 tail = Vector2.Lerp(source, focus, inward * .77f);
            WeaponLight.Streak(tail, head, 9 + phase * 8, tint,
                .48f * MathF.Sin(phase * MathHelper.Pi) * (1 - release));
        }
        // Turn the inward squeeze into a pressure wave just before the fan is released.
        float angle = aim.ToRotation() + MathHelper.PiOver2;
        WeaponLight.Ring(focus + aim * (60 * (1 - charge)), 102 - 77 * charge,
            ForgeColors.Air, .43f * (1 - release), .36f, angle);
        if (release > 0)
        {
            WeaponLight.Ring(focus + aim * (release * 45), 24 + release * 86,
                ForgeColors.Gold, .55f * (1 - release), .4f, angle);
            WeaponLight.Star(focus, 25 + release * 37, ForgeColors.Gold, .65f * release, angle);
        }
        Main.EntitySpriteDraw(wind, focus - Main.screenPosition, null, Color.White, (-aim).ToRotation(),
            wind.Size() * .5f, 1.18f - charge * .32f, 0);
        return false;
    }

    public override void AI()
    {
        if (Projectile.owner >= Main.maxPlayers)
        {
            Projectile.Kill();
            return;
        }

        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || player.noItems || player.CCed ||
            player.HeldItem.ModItem is not FurnaceBellows weapon ||
            !float.IsFinite(Projectile.velocity.LengthSquared()))
        {
            Projectile.Kill();
            return;
        }

        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Projectile.Center = player.MountedCenter;
        float range = weapon.Refit == 1 ? 410 : 300;

        if (Main.netMode != NetmodeID.Server && Projectile.timeLeft % 2 == 0)
        {
            Vector2 wind = aim.RotatedBy(Main.rand.NextFloat(-.45f, .45f));
            Dust.NewDustPerfect(Projectile.Center + wind * Main.rand.NextFloat(90, range),
                DustID.Smoke, -wind * 8f).noGravity = true;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && Projectile.timeLeft % 5 == 0 &&
            player.ownedProjectileCounts[Type] <= 1)
            Pull(aim, range);

        if (Projectile.timeLeft > 6)
            return;

        if (Mine)
        {
            int half = Projectile.ai[0] == 2 ? 4 : 3;
            for (int i = -half; i <= half; ++i)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                    Projectile.velocity.RotatedBy(i * .145f), ModContent.ProjectileType<BellowsFlame>(),
                    Projectile.damage, Projectile.knockBack, Projectile.owner, Projectile.ai[0]);
            }
        }
        Projectile.Kill();
    }

    private const float PullDistance = 94f;

    private void Pull(Vector2 aim, float range)
    {
        Vector2 focus = Projectile.Center + aim * PullDistance;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.boss || npc.realLife >= 0 || npc.knockBackResist <= 0 || npc.friendly ||
                npc.CountsAsACritter || !npc.CanBeChasedBy(Projectile) || !npc.WithinRange(Projectile.Center, range) ||
                Vector2.Dot(aim, (npc.Center - Projectile.Center).SafeNormalize(Vector2.Zero)) < .75f ||
                !Collision.CanHitLine(Projectile.Center, 1, 1, npc.position, npc.width, npc.height))
                continue;

            Vector2 pull = Vector2.Clamp((focus - npc.Center) * .2f, new Vector2(-10), new Vector2(10));
            npc.velocity = Vector2.Lerp(npc.velocity, pull, MathHelper.Clamp(npc.knockBackResist * .7f, 0, 1));
            npc.netUpdate = true;
        }
    }
}

public sealed class BellowsFlame : ForgeShot
{
    public override void SetDefaults() => SetShot(DamageClass.Magic, 22, 24, 3);

    public override void AI()
    {
        Projectile.rotation += .28f;
        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(Projectile.Center, .8f, .25f, .05f);
            Dust.NewDustPerfect(Projectile.Center, DustID.Torch, Projectile.velocity * -.12f).noGravity = true;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        target.AddBuff(BuffID.OnFire, 180);
}
