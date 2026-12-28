using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.ForgeArms;

public sealed class OverclockedHellBell : HellBell
{
    protected override int StockType => ModContent.ItemType<HellBell>();
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 70;
        Item.rare = ItemRarityID.Lime;
    }
}

public class HellBell : ForgeWeapon
{
    public override int Index => 1;
    private bool lowerBarrel;

    public override void SetDefaults()
    {
        Configure(DamageClass.Ranged, 40, 28, ProjectileID.Bullet, 9f);
        Item.useAmmo = AmmoID.Bullet;
        Item.noUseGraphic = true;
        Item.UseSound = SoundID.Item36;
    }

    public override float UseSpeedMultiplier(Player player) =>
        (player.altFunctionUse == 2 ? .57f : 1f) * (Refit == 2 ? 1.18f : 1f);

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        Vector2 direction = velocity.SafeNormalize(Vector2.UnitX * player.direction);
        bool both = player.altFunctionUse == 2;
        int side = both ? 0 : lowerBarrel ? 1 : -1;
        if (Refit == 1) velocity *= 1.25f;
        int action = Projectile.NewProjectile(source, player.MountedCenter, velocity, ModContent.ProjectileType<BellAction>(),
            0, 0, player.whoAmI, side, Math.Max(1, player.itemAnimationMax), Overclocked ? 1 : 0);
        bool burst = !both && Overclocked && (uint)action < Main.maxProjectiles &&
            Main.projectile[action].ModProjectile is BellAction gun &&
            gun.Queue(source, type, damage, knockback, Refit);

        for (int barrel = -1; barrel <= 1; barrel += 2)
        {
            if (!both && side != barrel) continue;
            Vector2 muzzle = BellAction.Muzzle(player, direction, barrel, Overclocked);
            BellAction.Pellets(player, source, muzzle, velocity, barrel, type, damage, knockback, Refit,
                burst ? 1 : 2, false);
            if (Refit == 3)
                Projectile.NewProjectile(source, muzzle, direction.RotatedBy(barrel * .06f) * 11f,
                    ModContent.ProjectileType<SlagRound>(), damage, knockback, player.whoAmI);
        }

        if (both || lowerBarrel)
        {
            // One forged core per pair of barrels. All ten real pellets keep their original ammo behavior.
            Vector2 mouth = BellAction.Muzzle(player, direction, side, Overclocked);
            int target = Overclocked ? SlagRound.FindTarget(mouth, direction) : -1;
            float power = both ? 2.5f : Overclocked ? 2.2f : 1.8f;
            Projectile.NewProjectile(source, mouth, velocity, ModContent.ProjectileType<SlagRound>(),
                (int)(damage * power), knockback, player.whoAmI, Overclocked ? 2 : 1, target + 1);
        }

        if (both)
        {
            if (Overclocked)
                Projectile.NewProjectile(source, player.MountedCenter + direction * 20, direction * 16,
                    ModContent.ProjectileType<ForgeWave>(), damage * 3, knockback, player.whoAmI, 1);
            // Cancel opposing momentum before the kick so a downward shot can catch a fall.
            float incoming = Vector2.Dot(player.velocity, direction);
            if (incoming > 0) player.velocity -= direction * incoming;
            player.velocity -= direction * (Refit == 2 ? 16f : 12f);
            player.velocity = Vector2.Clamp(player.velocity, new Vector2(-22), new Vector2(22));
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
        }
        else
        {
            lowerBarrel = !lowerBarrel;
        }
    }
}

// A single held sprite, sliced at the breech and between the two barrels.
// Only the shooter retains the ammo source for the second beat of the same use.
public sealed class BellAction : ForgeShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/ForgeArms/HellBell";
    private EntitySource_ItemUse_WithAmmo ammo;
    private int bullet, power;
    private float kick;
    private byte part;
    private int Age => 120 - Projectile.timeLeft;
    private int Side => (int)Projectile.ai[0];
    private bool Open => Projectile.ai[2] > 0;
    private int Delay => Math.Clamp((int)Projectile.ai[1] / 3, 1, 5);

    public override void SetDefaults()
    {
        SetShot(DamageClass.Ranged, 8, 120, -1);
        Projectile.tileCollide = false;
        Projectile.friendly = false;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    internal bool Queue(EntitySource_ItemUse_WithAmmo source, int type, int damage, float knockback, byte refit)
    {
        if (Projectile.ai[1] <= 1) return false;
        ammo = source;
        bullet = type;
        power = damage;
        kick = knockback;
        part = refit;
        return true;
    }

    internal static Vector2 Muzzle(Player player, Vector2 aim, int side, bool open)
    {
        Vector2 start = player.MountedCenter;
        Vector2 end = start + aim * 36 + aim.RotatedBy(MathHelper.PiOver2) *
            (side * (open ? 8 : 4) * player.direction * player.gravDir);
        return Collision.CanHitLine(start, 1, 1, end, 1, 1) ? end : start;
    }

    internal static void Pellets(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 muzzle,
        Vector2 velocity, int side, int type, int damage, float knockback, byte refit, int outer, bool follow)
    {
        float spread = refit switch { 1 => .048f, 2 => .138f, _ => .087f };
        for (int i = -outer; i <= outer; i++)
        {
            if (follow && Math.Abs(i) != outer) continue;
            float angle = spread * (i - side * .25f * player.direction * player.gravDir);
            Projectile.NewProjectile(source, muzzle, velocity.RotatedBy(angle), type, damage, knockback, player.whoAmI);
        }
    }

    public override void AI()
    {
        if (Projectile.owner >= Main.maxPlayers || Age >= Projectile.ai[1])
        {
            Projectile.Kill();
            return;
        }
        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || player.CCed || player.noItems || player.HeldItem.ModItem is not HellBell)
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = player.MountedCenter;
        player.heldProj = Projectile.whoAmI;
        if (Main.netMode != NetmodeID.Server)
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                Projectile.velocity.ToRotation() - MathHelper.PiOver2);
        if (!Open || Side == 0 || Age != Delay) return;
        if (Mine && ammo != null && player.HeldItem == ammo.Item)
        {
            Vector2 muzzle = Muzzle(player, Projectile.velocity.SafeNormalize(Vector2.UnitX), Side, true);
            Pellets(player, ammo, muzzle, Projectile.velocity, Side, bullet, power, kick, part, 2, true);
            ammo = null;
        }
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item41 with { Volume = .58f, Pitch = .16f }, Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Projectile.owner >= Main.maxPlayers) return false;
        Player player = Main.player[Projectile.owner];
        int item = Open ? ModContent.ItemType<OverclockedHellBell>() : ModContent.ItemType<HellBell>();
        Texture2D gun = TextureAssets.Item[item].Value;
        Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float flip = player.direction * player.gravDir;
        Vector2 down = aim.RotatedBy(MathHelper.PiOver2) * flip;
        float flash = Math.Clamp(1 - (Age - (Open && Side != 0 && Age >= Delay ? Delay : 0)) / 6f, 0, 1);
        float recoil = flash * (Side == 0 ? 7 : 4);
        float spread = Open ? Math.Clamp(1 - Age / Projectile.ai[1], 0, 1) : 0;
        Vector2 grip = Projectile.Center - aim * (13 + recoil);
        SpriteEffects effects = flip < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Color tint = Color.Lerp(lightColor, Color.White, .38f);
        Main.EntitySpriteDraw(gun, grip - Main.screenPosition, new Rectangle(0, 0, 28, 30),
            tint, aim.ToRotation(), new Vector2(0, flip < 0 ? 19 : 11), 1, effects);
        for (int i = -1; i <= 1; i += 2)
        {
            bool fired = Side == 0 || Side == i;
            float travel = spread * 4;
            Vector2 joint = grip + aim * (28 - (fired ? flash * 3 : 0)) + down * (i * travel);
            Vector2 lip = joint + aim * 24 + down * (i * 4);
            int cut = Open ? 13 : 11;
            Rectangle slice = i < 0 ? new(28, 0, 24, cut) : new(28, cut, 24, 30 - cut);
            Main.EntitySpriteDraw(gun, joint - Main.screenPosition, slice, tint,
                aim.ToRotation(), new Vector2(0, i * flip < 0 ? slice.Height : 0), 1, effects);
            WeaponLight.Beam(joint, lip, 9, ForgeColors.Air, spread * .42f);
            if (!fired || flash <= 0) continue;
            WeaponLight.Glow(lip, 40, ForgeColors.Iron, flash * .58f);
            WeaponLight.Streak(lip, lip + aim * (22 + flash * 21), 19, ForgeColors.Gold, flash);
            WeaponLight.Ring(lip + aim * (19 - 14 * flash), 39 - flash * 17, ForgeColors.Air,
                flash * .62f, .34f, down.ToRotation());
        }
        return false;
    }
}

public sealed class SlagRound : ForgeShot
{
    private bool Core => Projectile.ai[0] > 0;
    private bool Explosive => Projectile.ai[0] == 2;

    // Only the shooter selects a target. Prefer a centric shot over a closer enemy at the rim.
    internal static int FindTarget(Vector2 mouth, Vector2 direction)
    {
        int target = -1;
        float closest = 144;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy() || npc.CountsAsACritter) continue;
            Vector2 delta = npc.Center - mouth;
            float ahead = Vector2.Dot(delta, direction);
            if (ahead is <= 0 or > 760) continue;
            float offset = (delta - direction * ahead).Length();
            float score = offset + ahead * .05f;
            if (score >= closest || offset > ahead * .22f + 16 ||
                !Collision.CanHitLine(mouth, 1, 1, npc.position, npc.width, npc.height)) continue;
            closest = score;
            target = npc.whoAmI;
        }
        return target;
    }

    public override void SetDefaults() => SetShot(DamageClass.Ranged, 12, 60, 3);

    public override void AI()
    {
        if (Core)
        {
            Projectile.extraUpdates = 1;
            int target = (int)Projectile.ai[1] - 1;
            if (Explosive && (uint)target < Main.maxNPCs && Main.npc[target].CanBeChasedBy(Projectile))
            {
                Vector2 delta = Main.npc[target].Center - Projectile.Center;
                if (Vector2.Dot(delta, Projectile.velocity) > 0)
                {
                    float turn = MathHelper.WrapAngle(delta.ToRotation() - Projectile.velocity.ToRotation());
                    Projectile.velocity = Projectile.velocity.RotatedBy(Math.Clamp(turn, -.044f, .044f));
                }
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Core) Projectile.velocity.Y += .18f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Core) modifiers.ArmorPenetration += 32;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire, 180);
        if (Mine && Explosive)
            ForgeBurst.Spawn(Projectile, Projectile.Center);
    }

    public override void PostDraw(Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector2 nose = Projectile.Center + Projectile.rotation.ToRotationVector2() * 5;
        float flash = MathHelper.Clamp((Projectile.timeLeft - 50) / 10f, 0f, 1f);
        if (Core)
        {
            float fade = Math.Min(1, Projectile.timeLeft / 8f);
            Vector2 tail = Projectile.velocity * Math.Min(5, 61 - Projectile.timeLeft);
            WeaponLight.Streak(nose - tail, nose, 14, ForgeColors.Gold, fade * .84f);
            for (int i = -1; i <= 1; i += 2)
            {
                float twist = MathF.Cos(Projectile.timeLeft * .27f) * i;
                Vector2 strand = tail.RotatedBy(twist * .17f) * .76f;
                WeaponLight.Streak(nose - strand, nose, 10, Explosive ? ForgeColors.Air : ForgeColors.Iron, fade * .72f);
            }
        }
        WeaponLight.Glow(nose, 24 + 10 * flash, ForgeColors.Iron, .35f);
        WeaponLight.Star(nose, 11 + 16 * flash, ForgeColors.Gold, .35f + flash * .42f, Projectile.rotation);
    }
}
