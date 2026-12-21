using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class TriadResonanceBolt : WyrmPlayerShot
{
    // Modes 0..2 are the three core attacks. Impact sparks carry the attacking
    // player's native projectile owner to the server, even on simultaneous hits.
    private const int Spark = 3;
    internal const int Shatter = 7;
    private int Mode => (int)Projectile.ai[0];
    private int SparkSoul => Mode == Spark + 3 ? 1 : Mode - Spark;

    internal override bool Derived => true;
    internal override int MarkSoul => Mode < Spark ? Mode : -1;

    internal static void Impact(Player owner, NPC target, DamageClass damageClass, int mark, bool anchor)
    {
        int kind = damageClass == DamageClass.Melee ? 1 : damageClass == DamageClass.Ranged ? 2 :
            damageClass == DamageClass.Magic ? 3 : damageClass == DamageClass.Summon ? 4 : 0;
        Projectile.NewProjectile(owner.GetSource_OnHit(target), target.Center, Vector2.Zero,
            ModContent.ProjectileType<TriadResonanceBolt>(), 0, 0, owner.whoAmI,
            Spark + (mark < 0 ? 3 : mark), target.whoAmI, kind + (anchor ? 8 : 0));
    }

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 7;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults() => Defaults(24, 75, DamageClass.Generic, -1);
    public override bool? CanDamage() => Mode >= Spark ? false : null;

    public override void AI()
    {
        int index = (int)Projectile.ai[1];
        NPC target = (uint)index < Main.maxNPCs ? Main.npc[index] : null;
        if (Projectile.localAI[0]++ == 0)
        {
            if (Mode >= Spark)
                Projectile.timeLeft = 10;
            else if (Mode != 2)
                Projectile.penetrate = Mode == 0 ? 1 : 3;
        }
        if (Mode >= Spark)
        {
            if (Projectile.localAI[1] == 0)
                ImpactEffect(target);
            return;
        }
        if (Mode != 2 || Projectile.localAI[0] < 12)
            Home(Mode == 2 ? 38 : 30, Mode == 0 ? .48f : .32f, 1400, index);
        Projectile.rotation = Projectile.velocity.ToRotation();
        Glow(Mode);
    }

    private void ImpactEffect(NPC target)
    {
        // Finish once, retaining the projectile for its local ten-frame visual.
        Projectile.localAI[1] = 1;
        if (Mode == Shatter)
        {
            if (Main.netMode != NetmodeID.Server)
            {
                for (int i = 0; i < 3; i++)
                    WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(i), 16);
                SoundEngine.PlaySound(SoundID.Shatter, Projectile.Center);
            }
            return;
        }
        if (Mode < Spark || Mode > Spark + 3 || Projectile.owner >= Main.maxPlayers ||
            !Owner.active || Owner.dead || target == null || !target.active || target.life <= 0 ||
            target.friendly || target.dontTakeDamage || !target.WithinRange(Projectile.Center, 960))
            return;

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            // A melee impact can arrive ahead of the first strike on this NPC.
            if (!UndyingTriadMarkNPC.Body(target).playerInteraction[Projectile.owner])
            {
                if (Projectile.localAI[0] < 3)
                    Projectile.localAI[1] = 0;
                return;
            }
            int flags = (int)Projectile.ai[2];
            if ((flags & 8) != 0)
                BlightAnchorScythe.Refract(Owner, target);
            if (Mode < Spark + 3)
            {
                DamageClass damageClass = (flags & 7) switch
                {
                    1 => DamageClass.Melee,
                    2 => DamageClass.Ranged,
                    3 => DamageClass.Magic,
                    4 => DamageClass.Summon,
                    _ => DamageClass.Generic
                };
                UndyingTriadMarkNPC.Apply(target, Owner, damageClass, Mode - Spark);
            }
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Mode == 2 ? WyrmArt.IntersectsLine(targetHitbox, Projectile.Center - Projectile.velocity,
            Projectile.Center + Projectile.velocity, 22) : null;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Mode < Spark)
        {
            Color soul = WyrmArt.Soul(Mode);
            WyrmStripDrawer.DrawTrail(Projectile, soul, Mode == 0 ? 30 : 18);
            if (Mode == 2)
                WyrmStripDrawer.DrawBeam(Projectile.Center - Projectile.velocity, Projectile.Center, soul, 10, 1, false);
            else
                WyrmArt.Core(Projectile.Center, soul, Projectile.rotation, Mode == 0 ? .45f : .28f);
            lightColor = soul;
            return true;
        }
        float fade = Projectile.timeLeft / 10f;
        if (Mode != Shatter)
        {
            float flash = fade * fade;
            WyrmArt.Light("SoftGlow", Projectile.Center, WyrmArt.Soul(SparkSoul) * flash, 0, .5f * fade);
            WyrmArt.Light("SoulStar", Projectile.Center, Color.White * flash, 1 - fade, .35f * fade);
            return false;
        }

        float spread = 1 - fade * fade;
        for (int i = 0; i < 3; i++)
        {
            float angle = i * MathHelper.TwoPi / 3 + spread * .7f;
            Color soul = WyrmArt.Soul(i) * fade;
            Vector2 offset = angle.ToRotationVector2() * (spread * 24);
            WyrmStripDrawer.DrawRing(Projectile.Center + offset, 10 + spread * (80 + i * 16),
                6 + 13 * fade, soul);
            WyrmArt.Light("SoulStar", Projectile.Center, soul, angle, 2.7f * fade);
        }
        WyrmArt.Light("SoftGlow", Projectile.Center, Color.White * fade, 0, 2 * fade);
        return false;
    }
}
