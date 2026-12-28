using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class OverclockedFurnaceBellows : FurnaceBellows
{
    protected override int StockType => ModContent.ItemType<FurnaceBellows>();
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 164;
        Item.rare = ItemRarityID.Lime;
    }
}

public class FurnaceBellows : ForgeWeapon
{
    public override int Index => 2;
    private int pressure;
    private ulong lastPump;

    public override void SetDefaults()
    {
        Configure(DamageClass.Magic, 90, 7, ModContent.ProjectileType<BellowsFlame>(), 13f);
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
        bool intake = player.altFunctionUse == 2;
        if (intake)
            type = ModContent.ProjectileType<BellowsIntake>();
        // Pressure belongs to this bellows. Each shot carries a snapshot, including the last gold jet.
        if (!Overclocked)
        {
            if (Main.GameUpdateCount - lastPump > 90) pressure = 0;
            if (!intake)
            {
                pressure = Math.Min(5, pressure + 1);
                lastPump = Main.GameUpdateCount;
            }
        }
        int mode = Overclocked ? 1 : pressure == 5 ? -1 : 0;
        if (intake) pressure = 0;
        if (Overclocked) velocity *= 1.3f;
        Projectile.NewProjectile(source, position, velocity, type, damage, knockback, player.whoAmI, Refit, mode);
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
        if (Projectile.ai[1] < 0)
        {
            // Three bright tongues fold into the nozzle, then meet on the pressure jet.
            for (int i = -1; i <= 1; i++)
            {
                Vector2 tail = focus + aim.RotatedBy(i * (.35f + charge * .8f)) * (77 - charge * 55);
                WeaponLight.Streak(tail, focus + aim * (release * 30), 15, ForgeColors.Iron, .65f);
            }
        }
        for (int i = 0; i < Projectile.ai[2] && i < 3; ++i)
        {
            Vector2 orbit = (charge * 11 + i * MathHelper.TwoPi / 3).ToRotationVector2();
            WeaponLight.Streak(focus + orbit.RotatedBy(-.7f) * (42 - 26 * charge),
                focus + orbit * (36 - 24 * charge), 13, ForgeColors.Gold, .8f);
        }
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
            (weapon is OverclockedFurnaceBellows) != (Projectile.ai[1] > 0) ||
            !float.IsFinite(Projectile.velocity.LengthSquared()))
        {
            Projectile.Kill();
            return;
        }

        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * player.direction);
        Projectile.Center = player.MountedCenter;
        float range = weapon.Refit == 1 ? 410 : 300;
        if (Mine && Projectile.ai[1] > 0 && Projectile.timeLeft == 30)
        {
            // Only consume our own cinders, once per use, never across a wall.
            foreach (Projectile spark in Main.ActiveProjectiles)
            {
                if (spark.owner != Projectile.owner || spark.ModProjectile is not GaleCinder || spark.ai[0] != 0 ||
                    !spark.WithinRange(Projectile.Center, range) ||
                    Vector2.Dot(aim, (spark.Center - Projectile.Center).SafeNormalize(aim)) < .75f ||
                    !Collision.CanHitLine(Projectile.Center, 1, 1, spark.Center, 1, 1))
                    continue;
                spark.ai[0] = 1;
                spark.ai[1] = aim.X * PullDistance;
                spark.ai[2] = aim.Y * PullDistance;
                spark.netUpdate = true;
                Projectile.ai[2]++;
                Projectile.netUpdate = true;
                if (Projectile.ai[2] >= 3) break;
            }
        }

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

        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item20 with { Volume = .65f, Pitch = -.28f }, Projectile.Center);
        if (Mine)
        {
            int half = Projectile.ai[0] == 2 ? 4 : 3;
            int flames = ModContent.ProjectileType<BellowsFlame>();
            bool storm = Projectile.ai[1] > 0 && Projectile.ai[2] > 0;
            Vector2 launch = Projectile.velocity;
            if (Projectile.ai[1] < 0)
            {
                // Intake stays fixed. Only the shooter steers the release, once, before the jets are synced.
                Vector2 cursor = (Main.MouseWorld - Projectile.Center).SafeNormalize(aim);
                float correction = MathHelper.WrapAngle(cursor.ToRotation() - aim.ToRotation());
                launch = launch.RotatedBy(Math.Clamp(correction, -.52f, .52f));
            }
            for (int i = -half; i <= half; ++i)
            {
                // Trade two jets for the travelling vortex, keeping a central shot.
                if (storm && Math.Abs(i) == 1) continue;
                bool compressed = Projectile.ai[1] < 0 && Math.Abs(i) <= 1;
                float spread = BellowsFlame.Spread(Projectile.ai[1], i);
                int damage = compressed ? (int)(Projectile.damage * (i == 0 ? 2.5f : 1.4f)) : Projectile.damage;
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                    launch.RotatedBy(i * spread * .22f), flames,
                    damage, Projectile.knockBack, Projectile.owner, Projectile.ai[0], Projectile.ai[1],
                    -10 + i);
            }
            if (storm)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, aim * 9f, flames,
                    (int)(Projectile.damage * (.55f + .1f * Projectile.ai[2])), Projectile.knockBack,
                    Projectile.owner, Projectile.ai[0], 1, Projectile.ai[2]);
        }
        Projectile.Kill();
    }

    private const float PullDistance = 94f;

    private void Pull(Vector2 aim, float range)
    {
        Vector2 focus = Projectile.Center + aim * PullDistance;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.friendly ||
                npc.CountsAsACritter || !npc.CanBeChasedBy(Projectile) || !npc.WithinRange(Projectile.Center, range) ||
                Vector2.Dot(aim, (npc.Center - Projectile.Center).SafeNormalize(Vector2.Zero)) < .75f ||
                !Collision.CanHitLine(Projectile.Center, 1, 1, npc.position, npc.width, npc.height))
                continue;

            if (npc.boss || npc.realLife >= 0 || npc.knockBackResist <= 0)
            {
                if (Projectile.ai[1] > 0 && (npc.boss || npc.knockBackResist <= 0))
                    npc.AddBuff(ModContent.BuffType<HeatSoak>(), 240);
                continue;
            }
            Vector2 pull = Vector2.Clamp((focus - npc.Center) * .2f, new Vector2(-10), new Vector2(10));
            npc.velocity = Vector2.Lerp(npc.velocity, pull, MathHelper.Clamp(npc.knockBackResist * .7f, 0, 1));
            npc.netUpdate = true;
        }
    }
}

public sealed class BellowsFlame : ForgeShot
{
    public override void SetDefaults() => SetShot(DamageClass.Magic, 22, 28, 4);

    private bool Storm => Projectile.ai[2] > 0;
    private bool Blue => Projectile.ai[1] > 0;
    private bool Compressed => Projectile.ai[1] < 0 &&
        (Projectile.ai[2] == 0 || Math.Abs(Projectile.ai[2] + 10) <= 1);
    private int Lifetime => Blue ? 48 : 44;
    internal static float Spread(float mode, float index) =>
        mode > 0 ? .035f : mode < 0 && Math.Abs(index) <= 1 ? .052f : .145f;
    private bool seeded;

    public override void AI()
    {
        if (Storm)
        {
            if (Projectile.localAI[0]++ == 0)
            {
                Projectile.penetrate = -1;
                Projectile.localNPCHitCooldown = 10;
                int diameter = 60 + 14 * Math.Clamp((int)Projectile.ai[2], 1, 3);
                Projectile.Resize(diameter, diameter);
            }
            Projectile.rotation += .32f;
            if (Main.netMode != NetmodeID.Server)
                Lighting.AddLight(Projectile.Center, .32f, .58f, .82f);
            return;
        }
        if (Projectile.localAI[0]++ == 0)
        {
            if (Blue) Projectile.penetrate = 8;
            // More substeps per tick, same step count and reach, including the extended nozzle.
            Projectile.extraUpdates = Compressed && Projectile.ai[2] < 0 ? 3 : 1;
            Projectile.timeLeft = Lifetime;
        }
        if (Blue && Projectile.timeLeft == 40) Seed();
        if (Projectile.ai[2] < 0 && Projectile.localAI[1] == 0 &&
            Lifetime - Projectile.timeLeft >= Math.Max(1, (int)(94 / Math.Max(1, Projectile.velocity.Length()))))
        {
            Projectile.localAI[1] = 1;
            float index = Projectile.ai[2] + 10;
            Projectile.velocity = Projectile.velocity.RotatedBy(index * Spread(Projectile.ai[1], index) * .78f);
        }
        Projectile.rotation += .28f;
        if (Main.netMode == NetmodeID.Server) return;
        Lighting.AddLight(Projectile.Center, Blue ? new Vector3(.25f, .65f, 1f) : new Vector3(.8f, .25f, .05f));
        if (Projectile.timeLeft % 4 == 0)
            Dust.NewDustPerfect(Projectile.Center, Blue ? DustID.IceTorch : DustID.Torch, -Projectile.velocity * .12f).noGravity = true;
    }

    private void Seed()
    {
        if (!Mine || seeded || !Blue || Projectile.ai[2] != 0) return;
        seeded = true;
        int cinder = ModContent.ProjectileType<GaleCinder>();
        if (Main.player[Projectile.owner].ownedProjectileCounts[cinder] < 6)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
                cinder, 0, 0, Projectile.owner);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Seed();
        return true;
    }

    // A travelling vortex follows its core along the floor. The outer flames cannot reach through walls.
    public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
    {
        if (Storm) width = height = 16;
        return true;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Storm)
        {
            Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearest, Projectile.Center) <= Projectile.width * Projectile.width * .25f &&
                Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.TopLeft(), targetHitbox.Width, targetHitbox.Height);
        }
        if (Projectile.ai[2] < 0) return null;
        float distance = 0;
        return projHitbox.Intersects(targetHitbox) ||
            Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Tail, Projectile.Center, 22, ref distance);
    }

    private Vector2 Tail => Projectile.Center - Projectile.velocity *
        Math.Clamp(Lifetime - Projectile.timeLeft, 0, Projectile.ai[2] < 0 ? 2 : Blue ? 14 : 7);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 center = Projectile.Center;
        if (Storm)
        {
            float fade = Math.Min(1, Projectile.timeLeft / 6f);
            float radius = Projectile.width * .5f;
            WeaponLight.Glow(center, radius * 2.5f, ForgeColors.Air, .27f * fade);
            for (int i = 0; i < 12; i++)
            {
                float angle = Projectile.rotation * (i % 2 == 0 ? 1 : -.72f) + i * 2.4f;
                Vector2 arm = angle.ToRotationVector2() * radius;
                Vector2 head = center + arm * (.68f + .3f * MathF.Sin(angle * 3));
                WeaponLight.Streak(center + arm.RotatedBy(i % 2 == 0 ? -.92f : .92f) * .83f,
                    head, 19, i % 2 == 0 ? ForgeColors.Air : ForgeColors.Gold, .7f * fade);
            }
            WeaponLight.Star(center, 28, ForgeColors.Gold, .67f * fade, Projectile.rotation);
            return false;
        }

        Color color = Blue ? ForgeColors.Air : ForgeColors.Iron;
        float intensity = Projectile.ai[2] == 0 ? .85f : .46f;
        if (!Blue) intensity *= Math.Min(1, Projectile.timeLeft / 6f);
        if (Compressed)
        {
            Vector2 side = Projectile.velocity.RotatedBy(MathHelper.PiOver2) * MathF.Sin(Projectile.rotation) * .5f;
            WeaponLight.Streak(Tail + side, center, 13, ForgeColors.Gold, intensity);
            WeaponLight.Star(center, Projectile.ai[2] == -10 ? 42 : 24, ForgeColors.Gold, intensity, Projectile.rotation);
        }
        WeaponLight.Streak(Tail, center, 34, color, intensity);
        WeaponLight.Beam(Tail, center, 15, Blue ? ForgeColors.Air : ForgeColors.Gold, intensity * .7f);
        WeaponLight.Glow(center, 32, color, intensity * .55f);
        if (!Blue) return base.PreDraw(ref lightColor);
        WeaponLight.Star(center, 24, new Color(205, 245, 255, 0), intensity, Projectile.rotation);
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Seed();
        target.AddBuff(BuffID.OnFire, 180);
    }
}

public sealed class GaleCinder : ForgeShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/ForgeArms/BellowsFlame";
    public override void SetDefaults()
    {
        SetShot(DamageClass.Magic, 6, 72, -1);
        Projectile.friendly = false;
        Projectile.tileCollide = false;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (Projectile.ai[0] == 0) return;
        if (Projectile.owner >= Main.maxPlayers || !Main.player[Projectile.owner].active)
        {
            Projectile.Kill();
            return;
        }
        Vector2 focus = Main.player[Projectile.owner].MountedCenter + new Vector2(Projectile.ai[1], Projectile.ai[2]);
        Vector2 delta = focus - Projectile.Center;
        Projectile.velocity = delta.RotatedBy(.33f) * .23f;
        if (delta.LengthSquared() < 64 || ++Projectile.localAI[0] >= 18) Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Projectile.ai[0] > 0)
            WeaponLight.Streak(Projectile.Center - Projectile.velocity, Projectile.Center, 16, ForgeColors.Air, .7f);
        float pulse = .73f + .23f * MathF.Sin(Projectile.timeLeft * .24f);
        WeaponLight.Glow(Projectile.Center, 28, ForgeColors.Air, pulse * .6f);
        WeaponLight.Star(Projectile.Center, 16, ForgeColors.Gold, pulse, Projectile.timeLeft * .07f);
        return false;
    }
}
