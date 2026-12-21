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
    private readonly Vector2[] chain = new Vector2[3];
    private int links;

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

    public override void SetDefaults() => Defaults(24, 75, DamageClass.Generic, -1);
    public override bool? CanDamage() => Mode >= Spark ? false : null;

    public override void AI()
    {
        int index = (int)Projectile.ai[1];
        NPC target = (uint)index < Main.maxNPCs ? Main.npc[index] : null;
        if (Projectile.localAI[0]++ == 0)
        {
            if (Mode != 1)
                Projectile.timeLeft = Mode >= Spark ? 10 : 14;
            if (Mode == 2)
                BuildChain(target);
            else if (Mode == 0 && Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item74, Projectile.Center);
        }
        if (Mode >= Spark && Projectile.localAI[1] == 0)
            ImpactEffect(target);
        if (Mode == 1)
        {
            if (target == null || !target.CanBeChasedBy(Projectile))
                target = Nearest(Projectile.Center, 720);
            if (target != null)
                Projectile.velocity = Vector2.Lerp(Projectile.velocity,
                    (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 26, .25f);
            if (Main.netMode != NetmodeID.Server)
                Projectile.rotation = Projectile.velocity.ToRotation();
            Glow(1);
        }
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
        if (Main.netMode != NetmodeID.Server)
            WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(SparkSoul), 5);
    }

    private void BuildChain(NPC first)
    {
        if (first == null)
            return;
        chain[links++] = first.Center;
        NPC second = Nearest(first.Center, 360, first.whoAmI);
        if (second == null)
            return;
        chain[links++] = second.Center;
        NPC third = Nearest(second.Center, 360, second.whoAmI, first.whoAmI);
        if (third != null)
            chain[links++] = third.Center;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Mode == 0)
            return WyrmArt.Band(targetHitbox, Projectile.Center, 0, 320);
        if (Mode != 2)
            return null;
        for (int i = 0; i < links; i++)
            if (WyrmArt.IntersectsLine(targetHitbox, i == 0 ? Projectile.Center : chain[i - 1], chain[i], 18))
                return true;
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Mode == 1)
        {
            lightColor = WyrmArt.Soul(1);
            return true;
        }
        if (Mode == 2)
        {
            for (int i = 0; i < links; i++)
                WyrmStripDrawer.DrawBeam(i == 0 ? Projectile.Center : chain[i - 1], chain[i],
                    WyrmArt.Soul(2), 9, 1, false);
        }
        else if (Mode == 0 || Mode is >= Spark and <= Shatter)
        {
            float t = 1 - Projectile.timeLeft / (Mode == 0 ? 14f : 10f);
            int rings = Mode == Shatter ? 3 : 1;
            for (int i = 0; i < rings; i++)
            {
                int soul = Mode == 0 ? 0 : Mode == Shatter ? i : SparkSoul;
                WyrmStripDrawer.DrawRing(Projectile.Center, 8 + t * (Mode == 0 ? 152 : 54 + i * 18),
                    9 - 6 * t, WyrmArt.Soul(soul) * (1 - t));
            }
        }
        return false;
    }
}
