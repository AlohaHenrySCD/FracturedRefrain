using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightboneBowHoldout : WyrmPlayerShot
{
    private const int Full = 33;
    private ref float Charge => ref Projectile.ai[0];
    private bool flashed;
    private Vector2 sentAim;

    public override void SetDefaults() => Defaults(12, 2, DamageClass.Ranged, -1);
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (!Owner.active || Owner.dead || Owner.CCed || Owner.noItems || Owner.HeldItem.ModItem is not BlightboneBow bow)
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 2;
        if (Local)
        {
            Vector2 aim = (Main.MouseWorld - Owner.MountedCenter).SafeNormalize(Projectile.velocity);
            if (Vector2.DistanceSquared(aim, sentAim) > .001f && Charge % 5 == 0)
            {
                sentAim = aim;
                Projectile.netUpdate = true;
            }
            Projectile.velocity = aim;
        }
        Hold(Projectile.velocity);
        Projectile.Center = Owner.MountedCenter + Projectile.velocity * 24;
        Charge++;
        if (Charge >= Full && !flashed && Main.netMode != NetmodeID.Server)
        {
            flashed = true;
            SoundEngine.PlaySound(SoundID.Item37 with { Pitch = .6f }, Projectile.Center);
            WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(1), 12);
        }
        if (Local && (!Owner.channel || Charge >= Full))
        {
            bool fired = Release(bow);
            if (!Owner.channel || !fired || !Owner.HasAmmo(Owner.HeldItem))
                Projectile.Kill();
            else
            {
                Charge = 0;
                flashed = false;
                Projectile.netUpdate = true;
            }
        }
        if (Charge < Full)
            flashed = false;
    }

    private bool Release(BlightboneBow bow)
    {
        bow.Releasing = true;
        try
        {
            if (!Owner.PickAmmo(Owner.HeldItem, out int type, out float speed, out int damage,
                out float kb, out int ammo))
                return false;
            bool full = Charge >= Full;
            // A new draw after an automatic shot has no fresh vanilla animation.
            if (!full)
                MaintainUseTime(CombinedHooks.TotalUseTime(bow.Item.useTime, Owner, bow.Item) - (int)Charge + 1);
            int bone = ModContent.ProjectileType<BlightScytheArrow>();
            bool wood = type == ProjectileID.WoodenArrowFriendly;
            var source = new EntitySource_ItemUse_WithAmmo(Owner, Owner.HeldItem, ammo,
                full && !wood ? TriadAttackSource.FullDraw : null);
            Vector2 velocity = Projectile.velocity * speed * (full && wood ? 2 : 1);
            Projectile.NewProjectile(source, Projectile.Center, velocity, wood ? bone : type,
                full ? damage * 2 : damage, kb, Projectile.owner, wood && full ? 2 : 0);
            if (!full)
                for (int side = -1; side <= 1; side += 2)
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                        velocity.RotatedBy(side * .12f), bone, damage * 2 / 3, kb, Projectile.owner, 1);
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item5, Projectile.Center);
            return true;
        }
        finally
        {
            bow.Releasing = false;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 dir = Projectile.velocity;
        Vector2 limb = dir.RotatedBy(MathHelper.PiOver2) * 27;
        Vector2 nock = Projectile.Center - dir * (12 + Charge / Full * 20);
        for (int sign = -1; sign <= 1; sign += 2)
            WyrmArt.Line(Main.spriteBatch, Projectile.Center - dir * 13 + limb * sign,
                nock, Color.Lerp(WyrmArt.Soul(1), Color.White, Charge / Full), 2);
        DrawItem(Projectile.Center, dir.ToRotation(), new Vector2(.5f), 1.12f);
        WyrmArt.Light("SoulStar", nock, WyrmArt.Soul(1), Charge * .12f, .15f + Charge / Full * .5f);
        return false;
    }
}
