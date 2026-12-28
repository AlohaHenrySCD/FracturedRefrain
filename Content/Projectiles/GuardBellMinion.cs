using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Content.Projectiles.ClockworkMotion;

namespace FracturedRefrain.Content.Projectiles;

public sealed class GuardBellMinion : ModProjectile
{
    private ClockworkMotion motion;
    private bool Local => Projectile.owner == Main.myPlayer;
    private ref float Beat => ref Projectile.ai[0];
    private ref float Target => ref Projectile.ai[1];
    private ref float Heavy => ref Projectile.ai[2];

    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 26;
        Projectile.minion = Projectile.friendly = Projectile.netImportant = true;
        Projectile.minionSlots = 1;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool MinionContactDamage() => true;
    public override bool? CanDamage() => Target > 0 && Beat is >= 13 and <= 21 ? null : false;
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Heavy == target.whoAmI + 1)
            modifiers.SourceDamage *= 1.65f;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || Local && !owner.HasBuff<Buffs.GuardBellBuff>())
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 3;
        Beat = (Beat + 1) % 30;
        int rank = 0;
        foreach (Projectile other in Main.ActiveProjectiles)
        {
            if (other.owner != Projectile.owner || other.type != Type || other.identity >= Projectile.identity)
                continue;
            rank++;
            if (Local && Projectile.localAI[0] == 0)
                Beat = (other.ai[0] + (other.whoAmI < Projectile.whoAmI ? 0 : 1)) % 30;
        }
        Projectile.localAI[0] = 1;
        if (Local && (Beat == 1 || Target == 0 && Beat < 13))
        {
            NPC chosen = Projectile.OwnerMinionAttackTargetNPC;
            if (chosen == null || !chosen.CanBeChasedBy(Projectile) || !chosen.WithinRange(owner.Center, 640))
            {
                chosen = null;
                float best = 640;
                foreach (NPC npc in Main.ActiveNPCs)
                {
                    float distance = npc.Distance(owner.Center);
                    if (distance >= best || !npc.CanBeChasedBy(Projectile) || !Collision.CanHitLine(
                        owner.position, owner.width, owner.height, npc.position, npc.width, npc.height))
                        continue;
                    chosen = npc;
                    best = distance;
                }
            }
            float next = chosen == null ? 0 : chosen.whoAmI + 1;
            if (next != Target)
            {
                Target = next;
                Projectile.netUpdate = true;
            }
        }

        int index = (int)Target - 1;
        Vector2 home = owner.Center + new Vector2((rank % 2 == 0 ? 1 : -1) * (32 + rank * 14), -46);
        Vector2 goal = home;
        if ((uint)index < Main.maxNPCs && Main.npc[index].CanBeChasedBy(Projectile))
        {
            NPC npc = Main.npc[index];
            Vector2 side = Vector2.UnitX.RotatedBy(rank * 2.4);
            goal = npc.Center + side * 80;
            if (Beat == 13)
            {
                Array.Clear(Projectile.localNPCImmunity);
                Projectile.velocity = (npc.Center - Projectile.Center + npc.velocity * 4).SafeNormalize(-side) * 20;
                if (Local)
                {
                    Heavy = owner.GetModPlayer<GuardRhythm>().Consume(index) ? Target : 0;
                    Projectile.netUpdate = true;
                }
            }
        }
        else if (Local && Target != 0)
        {
            Target = 0;
            Projectile.netUpdate = true;
        }
        if (Local && !Projectile.WithinRange(owner.Center, 1500))
        {
            Target = Heavy = 0;
            Projectile.Center = home;
            Projectile.netUpdate = true;
        }
        if (CanDamage() == false)
        {
            Vector2 delta = goal - Projectile.Center;
            Projectile.velocity = delta.SafeNormalize(Vector2.Zero) * Math.Min(38, delta.Length() * .34f);
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        motion.RecordHit(target, Projectile.Center, Heavy == target.whoAmI + 1 ? Gold : Cyan);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 center = Projectile.Center;
        Vector2 velocity = Projectile.velocity;
        bool striking = CanDamage() != false;
        bool heavy = striking && Heavy == Target;
        Color tint = heavy ? Gold : Cyan;
        int index = (int)Target - 1;
        Vector2 look = !striking && (uint)index < Main.maxNPCs && Main.npc[index] is { active: true } npc
            ? npc.Center - center : velocity;
        float facing = look.X < 0 ? -1 : 1;
        Vector2 aim = look.SafeNormalize(Vector2.UnitX * facing);
        float wind = Target > 0 && Beat < 13 ? Beat / 12f : 0;
        float lean = striking ? aim.X * .38f : MathHelper.Clamp(velocity.X * .01f, -.22f, .22f) - facing * wind * .18f;
        if (striking)
        {
            Vector2 tail = center - aim * Math.Min(heavy ? 65 : 45, (Beat - 12) * 20);
            Streak(tail, center, tint * (heavy ? .85f : .55f), heavy ? 30 : 18);
            if (heavy)
                Streak(tail - aim.RotatedBy(MathHelper.PiOver2) * 12, center, Cyan * .44f, 11);
        }
        Glow(center, heavy ? 65 : 43, tint * (striking ? .44f : .15f + .18f * wind));

        // Share a pivot and overlap the collar. The mask dips into the coat as the spring winds.
        Color metal = Color.Lerp(lightColor, Color.White, .74f);
        Vector2 down = Vector2.UnitY.RotatedBy(lean);
        float bob = striking ? 0 : MathF.Sin(Beat * MathHelper.TwoPi / 30) * 1.5f;
        Vector2 shoulder = center + Vector2.UnitY * bob;
        Main.EntitySpriteDraw(Item<Items.Armor.ClockCoat>(), shoulder + down * 6 - Main.screenPosition, null,
            metal, lean, new Vector2(14), .61f, SpriteEffects.None);
        Main.EntitySpriteDraw(Item<Items.Armor.BellMask>(), shoulder - down * (7 - 3 * wind) - Main.screenPosition,
            null, metal, lean, new Vector2(14), .72f, SpriteEffects.None);

        Vector2 grip = shoulder + new Vector2(facing * (7 - wind * 4), 5).RotatedBy(lean);
        float guard = -MathHelper.PiOver2 + facing * .32f;
        float angle = striking ? aim.ToRotation() : guard + MathHelper.WrapAngle(aim.ToRotation() - guard) * wind;
        Vector2 tip = striking ? center + aim * 16 : grip + angle.ToRotationVector2() * 14;
        Blade(tip, angle, .25f, metal);
        if (striking || wind > .5f)
            Star(tip, angle, heavy ? 45 : 24, tint * (striking ? 1 : wind));
        motion.DrawHit();
        return false;
    }
}
