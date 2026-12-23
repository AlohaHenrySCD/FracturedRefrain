using System;
using FracturedRefrain.Content.Buffs.SteelShudder;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.SteelShudder;

internal abstract class SteelRound : ModProjectile
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 6;
        Projectile.aiStyle = ProjAIStyleID.Arrow;
        AIType = ProjectileID.Bullet;
        Projectile.extraUpdates = 2;
        Projectile.timeLeft = 600;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.penetrate = this is WaterRound ? 3 : 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        if (this is DarkRound) Projectile.ArmorPenetration = 12;
    }

    public override bool? CanHitNPC(NPC target) => target.friendly || target.ModNPC is SteelResident ? false : null;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (this is DarkRound && target.life < target.lifeMax * .35f) modifiers.SourceDamage *= 1.12f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        switch (this)
        {
            case FireRound: target.AddBuff(BuffID.OnFire3, 300); break;
            case IceRound:
                target.AddBuff(BuffID.Frostburn2, 300);
                if (!target.boss && target.realLife < 0 && target.knockBackResist > 0)
                    target.AddBuff(ModContent.BuffType<FrostDrag>(), 90);
                break;
            case WaterRound: Projectile.damage = Math.Max(1, Projectile.damage * 3 / 4); break;
        }
        if (Main.netMode == NetmodeID.Server || Projectile.owner != Main.myPlayer) return;
        if (this is HolyRound or ExplosiveRound)
            Secondary(target.Center, this is HolyRound ? .35f : .50f, -1, target.whoAmI);
        if (this is not LightningRound) return;
        NPC last = target;
        for (int jump = 0; jump < 2; jump++)
        {
            NPC next = null;
            float distance = 240 * 240;
            foreach (NPC candidate in Main.ActiveNPCs)
            {
                if (candidate == target || candidate == last || !candidate.CanBeChasedBy(Projectile) ||
                    !Collision.CanHitLine(last.Center, 1, 1, candidate.Center, 1, 1)) continue;
                float d = last.DistanceSQ(candidate.Center);
                if (d >= distance) continue;
                distance = d;
                next = candidate;
            }
            if (next == null) break;
            Secondary(next.Center, jump == 0 ? .45f : .25f, next.whoAmI, target.whoAmI);
            last = next;
        }
    }

    private void Secondary(Vector2 center, float fraction, int only, int exclude) =>
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero,
            ModContent.ProjectileType<RoundBurst>(), Math.Max(1, (int)(Projectile.damage * fraction)),
            0, Projectile.owner, only + 1, exclude + 1, this is ExplosiveRound ? 1 : 0);
}
