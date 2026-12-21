using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingMiniWyrm : WyrmPlayerShot
{
    internal const int SealTime = 35;
    private const int OverloadTime = 240;
    private int Soul => (int)Projectile.ai[0];
    private ref float Stasis => ref Projectile.ai[1];
    private ref float Clock => ref Projectile.ai[2];
    private bool enraged, triangle, biting;
    private int volleyDelay;
    private bool Striking => triangle && Clock == 0;
    private NPC target;
    private Vector2 green, violet;
    internal override int MarkSoul => Soul;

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
        Defaults(44, 3, DamageClass.Summon, 10);
        Projectile.minion = Projectile.netImportant = true;
        Projectile.minionSlots = 1;
    }

    public override bool MinionContactDamage() => true;
    public override bool? CanDamage() => Stasis <= 0 &&
        (Striking || target != null && (Soul == 2 || biting)) ? null : false;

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
            if (Stasis == SealTime && Local)
                Projectile.netUpdate = true;
            if (--Stasis > 0)
                return;
            if (Local)
            {
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
                    ModContent.ProjectileType<UndyingMiniWyrmSpear>(), Projectile.damage * 6, 6,
                    Projectile.owner, UndyingMiniWyrmSpear.Nova, Soul);
                foreach (Projectile ally in Main.ActiveProjectiles)
                    if (ally.type == Type && ally.owner == Projectile.owner)
                        ally.ai[1] = -OverloadTime;
            }
        }

        enraged = Stasis < 0;
        if (enraged)
        {
            if (Stasis == -OverloadTime)
            {
                Projectile.netUpdate = Local;
                volleyDelay = 0;
                Array.Clear(Projectile.localNPCImmunity);
            }
            Stasis++;
        }
        Clock = (Clock + 1) % 75;
        FindAllies();
        Projectile.localNPCHitCooldown = Soul == 2 ? (enraged ? 5 : 9) : (enraged ? 6 : 10);
        if (volleyDelay > 0)
            volleyDelay--;
        target = Owner.HasMinionAttackTargetNPC ? Main.npc[Owner.MinionAttackTargetNPC] : null;
        if (target == null || !target.CanBeChasedBy(Projectile) || !target.WithinRange(Owner.Center, 1400))
            target = Nearest(Owner.Center, 1400);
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
                biting = enraged || Clock % 25 < 21;
                goal = biting ? target.Center + WyrmArt.Limit(target.velocity * 1.5f, 42) : target.Center + back * 92 - Vector2.UnitY * 38;
            }
            else
            {
                goal = target.Center + back * (Soul == 1 ? 235 : 365) - Vector2.UnitY * (Soul == 1 ? 90 : 170);
                if (Soul == 1 && Local && volleyDelay == 0)
                {
                    Vector2 dir = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
                    volleyDelay = enraged ? 9 : 14;
                    for (int side = -1; side <= 1; side += 2)
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                            dir.RotatedBy(side * .24f) * 28, ModContent.ProjectileType<UndyingMiniWyrmSpear>(),
                            (int)(Projectile.damage * (enraged ? 1.65f : 1)), 2, Projectile.owner, 0, target.whoAmI);
                }
            }
        }
        float speed = (biting ? 36 : 28) * (enraged ? 1.4f : 1);
        Projectile.velocity = Vector2.Lerp(Projectile.velocity,
            WyrmArt.Limit((goal - Projectile.Center) * (biting ? .8f : .22f), speed), biting ? .72f : .3f);
        if (Local && Clock == 0)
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
        triangle = false;
        if (Soul != 0 || Clock >= 9)
            return;
        Projectile g = null, v = null;
        foreach (Projectile ally in Main.ActiveProjectiles)
        {
            if (ally.type != Type || ally.owner != Projectile.owner || ally == Projectile)
                continue;
            if (ally.ai[1] > 0)
                continue;
            if (ally.ai[0] == 0 && ally.identity < Projectile.identity)
                return;
            if (ally.ai[0] == 1 && (g == null || ally.identity < g.identity))
                g = ally;
            if (ally.ai[0] == 2 && (v == null || ally.identity < v.identity))
                v = ally;
        }
        if (g != null && v != null)
        {
            triangle = true;
            green = g.Center;
            violet = v.Center;
            if (Striking)
                Array.Clear(Projectile.localNPCImmunity);
        }
    }

    public override void ModifyHitNPC(NPC npc, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= (enraged ? 1.65f : 1) * (Striking ? 2.5f : 1);

    public override void OnHitNPC(NPC npc, NPC.HitInfo hit, int damageDone)
    {
        if (Local && Soul == 0 && biting && !Striking && damageDone > 0)
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), npc.Center, Vector2.Zero,
                ModContent.ProjectileType<UndyingMiniWyrmSpear>(),
                (int)(Projectile.damage * (enraged ? 1.65f : 1) * .5f), 1, Projectile.owner,
                UndyingMiniWyrmSpear.Sparks, UndyingTriadMarkNPC.Body(npc).whoAmI);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Striking && (WyrmArt.IntersectsLine(targetHitbox, Projectile.Center, green, 22) ||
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
            WyrmArt.Core(Projectile.Center, soul, Main.GlobalTimeWrappedHourly * 3, .38f);
            Main.EntitySpriteDraw(box, at, frame, Color.White, 0, origin, .52f, SpriteEffects.None);
            Main.EntitySpriteDraw(WyrmArt.Texture("WyrmCasket_Glow"), at, frame, soul, 0, origin, .52f, SpriteEffects.None);
            return false;
        }
        if (enraged)
            WyrmArt.Core(Projectile.Center, soul, Clock * .18f, .62f);
        if (triangle)
        {
            WyrmStripDrawer.DrawBeam(Projectile.Center, green, WyrmArt.Soul(0), 18 - Clock, 1, false);
            WyrmStripDrawer.DrawBeam(green, violet, WyrmArt.Soul(1), 18 - Clock, 1, false);
            WyrmStripDrawer.DrawBeam(violet, Projectile.Center, WyrmArt.Soul(2), 18 - Clock, 1, false);
        }
        if (Soul == 2 && target != null && Stasis <= 0)
            WyrmStripDrawer.DrawBeam(Projectile.Center, target.Center, soul, enraged ? 14 : 9, 1, false);
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Texture2D glow = ModContent.Request<Texture2D>(Texture + "_Glow").Value;
        SpriteEffects flip = Projectile.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Main.EntitySpriteDraw(tex, at, null, Color.White, Projectile.rotation, tex.Size() / 2, 1, flip);
        Main.EntitySpriteDraw(glow, at, null, soul, Projectile.rotation, tex.Size() / 2, 1, flip);
        return false;
    }
}
