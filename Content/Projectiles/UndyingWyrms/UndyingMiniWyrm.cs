using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingMiniWyrm : WyrmPlayerShot
{
    private int Soul => (int)Projectile.ai[0];
    private ref float Stasis => ref Projectile.ai[1];
    private ref float Clock => ref Projectile.ai[2];
    private bool enraged, triangle, biting;
    private NPC target;
    private Vector2 green, violet;
    internal override int MarkSoul => Soul;
    internal override bool Derived => Stasis < 0;

    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;
    }

    public override void SetDefaults()
    {
        Defaults(44, 3, DamageClass.Summon, 24);
        Projectile.minion = Projectile.netImportant = true;
        Projectile.minionSlots = 1;
    }

    public override bool MinionContactDamage() => true;
    public override bool? CanDamage() => Stasis < 0 || Stasis == 0 &&
        (triangle || target != null && (Soul == 2 || biting)) ? null : false;

    public override void AI()
    {
        if (!Owner.active || Owner.dead || Local && !Owner.HasBuff<UndyingReliquaryBuff>())
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 3;
        if (Stasis > 0)
        {
            triangle = biting = enraged = false;
            target = null;
            Projectile.velocity = Vector2.Zero;
            if (Stasis == 180 && Local)
                Projectile.netUpdate = true;
            if (--Stasis == 0)
            {
                Stasis = -13;
                Projectile.localNPCHitCooldown = -1;
                Array.Clear(Projectile.localNPCImmunity);
                Projectile.netUpdate = Local;
            }
            else
                return;
        }
        if (Stasis < 0)
        {
            if (Stasis == -13 && Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Item74, Projectile.Center);
                WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(Soul), 24);
            }
            if (++Stasis < 0)
                return;
            Array.Clear(Projectile.localNPCImmunity);
            Projectile.netUpdate = Local;
        }

        Clock = (Clock + 1) % 180;
        FindAllies();
        Projectile.localNPCHitCooldown = enraged ? 14 : 24;
        target = Owner.HasMinionAttackTargetNPC ? Main.npc[Owner.MinionAttackTargetNPC] : null;
        if (target == null || !target.CanBeChasedBy(Projectile) || !target.WithinRange(Owner.Center, 1400))
            target = Nearest(Owner.Center, 950);
        Vector2 idle = Owner.Center + new Vector2((Projectile.minionPos + 1) * -46 * Owner.direction,
            -66 + MathF.Sin(Clock * MathHelper.TwoPi / 90) * 12);
        if (Local && !Projectile.WithinRange(Owner.Center, 1900))
        {
            Projectile.Center = idle;
            Projectile.netUpdate = true;
        }

        biting = false;
        Vector2 goal = idle;
        if (target != null)
        {
            Vector2 back = (Owner.Center - target.Center).SafeNormalize(Vector2.UnitX);
            if (Soul == 0)
            {
                biting = Clock % (enraged ? 30 : 45) < (enraged ? 19 : 26);
                goal = biting ? target.Center + WyrmArt.Limit(target.velocity * 2, 20) : target.Center + back * 145 - Vector2.UnitY * 58;
            }
            else
            {
                goal = target.Center + back * (Soul == 1 ? 235 : 365) - Vector2.UnitY * (Soul == 1 ? 90 : 170);
                if (Soul == 1 && Local && Clock % (enraged ? 20 : 36) == 0)
                {
                    Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, dir * 20,
                        ModContent.ProjectileType<UndyingMiniWyrmSpear>(), enraged ? Projectile.damage * 3 / 2 : Projectile.damage,
                        2, Projectile.owner);
                }
            }
        }
        float speed = (biting ? 26 : 17) * (enraged ? 1.4f : 1);
        Projectile.velocity = Vector2.Lerp(Projectile.velocity,
            WyrmArt.Limit((goal - Projectile.Center) * (biting ? .5f : .16f), speed), biting ? .45f : .22f);
        if (Local && Clock % 45 == 0)
            Projectile.netUpdate = true;
        if (Main.netMode != NetmodeID.Server)
        {
            Projectile.spriteDirection = (target?.Center.X - Projectile.Center.X ?? Projectile.velocity.X) < 0 ? -1 : 1;
            Projectile.rotation = Projectile.velocity.Y * .018f * Projectile.spriteDirection;
            if (enraged)
                Glow(Soul);
        }
    }

    private void FindAllies()
    {
        triangle = enraged = false;
        bool leader = Soul == 0 && Clock >= 165;
        Projectile g = null, v = null;
        foreach (Projectile ally in Main.ActiveProjectiles)
        {
            if (ally.type != Type || ally.owner != Projectile.owner || ally == Projectile)
                continue;
            if (ally.ai[1] > 0)
                enraged = true;
            if (!leader || ally.ai[1] != 0)
                continue;
            if (ally.ai[0] == 0 && ally.identity < Projectile.identity)
                leader = false;
            if (ally.ai[0] == 1 && (g == null || ally.identity < g.identity))
                g = ally;
            if (ally.ai[0] == 2 && (v == null || ally.identity < v.identity))
                v = ally;
        }
        if (leader && g != null && v != null)
        {
            triangle = true;
            green = g.Center;
            violet = v.Center;
            if (Clock == 165)
                Array.Clear(Projectile.localNPCImmunity);
        }
    }

    public override void ModifyHitNPC(NPC npc, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= Stasis < 0 ? 4 : (enraged ? 1.5f : 1) * (triangle ? 2 : 1);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Stasis < 0)
            return WyrmArt.Band(targetHitbox, Projectile.Center, 0, 410);
        if (triangle && (WyrmArt.IntersectsLine(targetHitbox, Projectile.Center, green, 22) ||
            WyrmArt.IntersectsLine(targetHitbox, green, violet, 22) ||
            WyrmArt.IntersectsLine(targetHitbox, violet, Projectile.Center, 22)))
            return true;
        if (Soul == 2 && target != null)
            return WyrmArt.IntersectsLine(targetHitbox, Projectile.Center, target.Center, 12);
        return biting && projHitbox.Intersects(targetHitbox);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 at = Projectile.Center - Main.screenPosition;
        Color soul = WyrmArt.Soul(Soul);
        if (Stasis > 0)
        {
            Texture2D box = WyrmArt.Texture("WyrmCasket");
            Rectangle frame = box.Frame(1, 3, 0, Soul);
            Vector2 origin = frame.Size() / 2;
            Main.EntitySpriteDraw(box, at, frame, Color.White, 0, origin, .52f, SpriteEffects.None);
            Main.EntitySpriteDraw(WyrmArt.Texture("WyrmCasket_Glow"), at, frame, soul, 0, origin, .52f, SpriteEffects.None);
            return false;
        }
        if (Stasis < 0)
            WyrmStripDrawer.DrawRing(Projectile.Center, (12 + Stasis) * 17, 12, soul);
        if (triangle)
        {
            WyrmStripDrawer.DrawBeam(Projectile.Center, green, WyrmArt.Soul(0), 10, 1, false);
            WyrmStripDrawer.DrawBeam(green, violet, WyrmArt.Soul(1), 10, 1, false);
            WyrmStripDrawer.DrawBeam(violet, Projectile.Center, WyrmArt.Soul(2), 10, 1, false);
        }
        if (Soul == 2 && target != null && Stasis == 0)
            WyrmStripDrawer.DrawBeam(Projectile.Center, target.Center, soul, 6, 1, false);
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Texture2D glow = ModContent.Request<Texture2D>(Texture + "_Glow").Value;
        SpriteEffects flip = Projectile.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Main.EntitySpriteDraw(tex, at, null, Color.White, Projectile.rotation, tex.Size() / 2, 1, flip);
        Main.EntitySpriteDraw(glow, at, null, soul, Projectile.rotation, tex.Size() / 2, 1, flip);
        return false;
    }
}
