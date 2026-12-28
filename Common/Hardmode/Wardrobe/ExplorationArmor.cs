using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.Arsenal.ExpeditionDraw;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

internal enum Echo { Sun, Reaper, Shield, Ray, Halo, Scythe, Shock, Pollen }

public sealed partial class WardrobePlayer
{
    private int glowCooldown, glow, bloomDelay, shieldTicks, guard, lastVariant, sickle;
    private int scytheDelay;
    private bool pendingShieldHeal;
    private int focus = -1, focusType, focusTime, sunTicks;
    private bool CanSpendShield => Set == Suit.Wake && Variant == 1 && souls > 0 && guard == 0;

    private void ResetExploration()
    {
        focusTime = sunTicks = glow = shieldTicks = guard = souls = sickle = 0;
        focus = -1;
    }

    private void Emit(Echo kind, Vector2 at, int power, NPC enemy = null, int index = 0)
    {
        DamageClass school = kind is Echo.Ray or Echo.Halo ? DamageClass.Magic : DamageClass.Generic;
        int damage = power == 0 ? 0 : (int)Player.GetTotalDamage(school).ApplyTo(power);
        Projectile.NewProjectile(Player.GetSource_Misc("ExplorationArmor"), at, Vector2.Zero,
            kind is Echo.Sun or Echo.Reaper or Echo.Shield
                ? ModContent.ProjectileType<ExplorationAura>() : ModContent.ProjectileType<ExplorationEffect>(),
            damage, 3, Player.whoAmI,
            (int)kind, enemy?.whoAmI ?? -1, index);
    }

    private void UpdateExploration()
    {
        if (lastVariant != Variant)
        {
            ResetExploration();
            lastVariant = Variant;
        }
        Echo aura = Set == Suit.Sun ? Echo.Sun : Variant == 0 ? Echo.Reaper : Echo.Shield;
        if (Set == Suit.Sun)
        {
            Player.endurance += .1f;
            Tick(ref glow);
            if (activate && !Main.eclipse && glowCooldown == 0)
            {
                glow = 480;
                glowCooldown = 960;
            }
            bool bright = Main.eclipse || glow > 0;
            if (focusTime > 0 && (uint)focus < Main.maxNPCs)
            {
                NPC npc = Main.npc[focus];
                focusTime--;
                sunTicks += bright ? 2 : 1;
                if (sunTicks >= 150 && npc.type == focusType && !npc.friendly && !npc.CountsAsACritter &&
                    npc.CanBeChasedBy() && npc.WithinRange(Player.Center, 1400))
                {
                    sunTicks = 0;
                    Emit(Echo.Ray, npc.Center - Vector2.UnitY * 280, 285, npc);
                    if (bright) Emit(Echo.Halo, Player.Center - Vector2.UnitY * 60, 126, npc);
                }
            }
        }
        else if (Variant == 1)
        {
            Tick(ref guard);
            ExplorationRules.Recharge(ref souls, ref shieldTicks);
        }

        int state = aura == Echo.Shield ? souls : aura == Echo.Sun && (glow > 0 || Main.eclipse) ? 1 : 0;
        Projectile icon = Arsenal.ArsenalWeapon.Find(Player.whoAmI, ModContent.ProjectileType<ExplorationAura>(), (int)aura);
        if (icon == null) Emit(aura, Player.Center, 0, index: state);
        else if (icon.ai[2] != state)
        {
            icon.ai[2] = state;
            icon.netUpdate = true;
        }
    }

    private void BreakShield()
    {
        guard = 45;
        souls--;
        pendingShieldHeal = true;
        Emit(Echo.Shock, Player.Center, 240);
    }

    private void ExplorationHit(NPC enemy, Projectile source)
    {
        if (Set == Suit.Sun)
        {
            focus = enemy.whoAmI;
            focusType = enemy.type;
            focusTime = 165;
        }
        else if (Set == Suit.Wake && Variant == 0)
        {
            if (!ExplorationRules.LaunchScythe(ref scytheDelay)) return;
            Emit(Echo.Scythe, ExplorationEffect.Orbit(Player, sickle), 110, enemy, sickle);
            sickle = (sickle + 1) % 5;
        }
        else if (Set == Suit.Grove && source != null)
        {
            bool whip = ProjectileID.Sets.IsAWhip[source.type];
            if (!whip && !source.minion && !ProjectileID.Sets.MinionShot[source.type]) return;
            int type = ModContent.ProjectileType<ParasiticBud>();
            Projectile bud = Arsenal.ArsenalWeapon.Find(Player.whoAmI, type, enemy.whoAmI);
            if (bud == null)
            {
                if (Player.ownedProjectileCounts[type] >= 12) return;
                Projectile.NewProjectile(Player.GetSource_Misc("Symbiosis"), enemy.Center, Vector2.Zero,
                    type, 42, 0, Player.whoAmI, enemy.whoAmI, enemy.type, 1);
            }
            else if (whip && bud.ai[2] >= 4 && bloomDelay == 0)
                Bloom(bud);
            else if (bud.ai[2] < 4)
            {
                bud.ai[2] = ExplorationRules.Grow((int)bud.ai[2]);
                bud.netUpdate = true;
            }
        }
    }

    internal void Bloom(Projectile bud)
    {
        if (!Owner || Set != Suit.Grove || bloomDelay > 0) return;
        bloomDelay = 180;
        Emit(Echo.Pollen, Player.Center, 0);
        bud.Kill();
    }

    public override void ModifyHitNPCWithProj(Projectile proj, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!Owner || Set != Suit.Grove || !proj.CountsAsClass(DamageClass.Summon)) return;
        Projectile bud = Arsenal.ArsenalWeapon.Find(Player.whoAmI, ModContent.ProjectileType<ParasiticBud>(), target.whoAmI);
        if (bud != null && bud.ai[1] == target.type) modifiers.FinalDamage *= 1 + .05f * bud.ai[2];
    }
}

public sealed class ParasiticBud : WardrobeProjectile
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.timeLeft = 181;
        Projectile.penetrate = -1;
        Projectile.ArmorPenetration = 30;
    }
    public override bool? CanHitNPC(NPC target) => target.whoAmI == Projectile.ai[0] ? null : false;
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= .5f + Projectile.ai[2] * .25f;

    public override void AI()
    {
        int id = (int)Projectile.ai[0];
        WardrobePlayer wardrobe = Wearer.GetModPlayer<WardrobePlayer>();
        bool mine = Main.myPlayer == Projectile.owner;
        if ((uint)id >= Main.maxNPCs || !Main.npc[id].CanBeChasedBy() || Main.npc[id].type != Projectile.ai[1] ||
            !Main.npc[id].WithinRange(Wearer.Center, 1400) || mine && wardrobe.Set != Suit.Grove)
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = Main.npc[id].Center;
        if (mine && Projectile.timeLeft <= 2) wardrobe.Bloom(Projectile);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        for (int i = 0; i < Projectile.ai[2]; i++)
        {
            Vector2 at = Projectile.Center + (i * MathHelper.PiOver2 + Projectile.timeLeft * .03f).ToRotationVector2() * 23;
            Line(Projectile.Center, at, 2, Color.LimeGreen);
            Ring(at, 5, Color.GreenYellow, 5);
        }
        return false;
    }
}

// A dedicated type lets the server set join visibility in SetDefaults, before reading AI.
// Transient attacks and healing waves never enter the late-join snapshot.
public sealed class ExplorationAura : ExplorationEffect
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.netImportant = true;
    }
}

public class ExplorationEffect : WardrobeProjectile
{
    public override string Texture => "Terraria/Images/Projectile_1";
    private Echo Kind => (Echo)Projectile.ai[0];
    private float Radius => (91 - Projectile.timeLeft) * 11;
    internal static Vector2 Orbit(Player owner, int i) => owner.Center +
        (Main.GameUpdateCount * .036f + i * MathHelper.TwoPi / 5).ToRotationVector2() * 64;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 540;
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.penetrate = -1;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => Kind is Echo.Ray or Echo.Scythe or Echo.Shock or Echo.Halo ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Kind == Echo.Shock ? targetHitbox.Distance(Projectile.Center) <= Radius : null;
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Kind == Echo.Scythe)
            modifiers.FinalDamage *= 1 + .25f * (1 - (float)target.life / target.lifeMax);
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Kind == Echo.Halo) target.AddBuff(BuffID.OnFire3, 240);
    }

    public override void AI()
    {
        WardrobePlayer wardrobe = Wearer.GetModPlayer<WardrobePlayer>();
        if (this is ExplorationAura)
        {
            Projectile.Center = Wearer.Center;
            Projectile.timeLeft = 3;
            bool valid = Kind == Echo.Sun ? wardrobe.Set == Suit.Sun :
                wardrobe.Set == Suit.Wake && wardrobe.Variant == (Kind == Echo.Shield ? 1 : 0);
            if (Main.myPlayer == Projectile.owner && !valid) Projectile.Kill();
            return;
        }
        if (Kind == Echo.Pollen)
        {
            // Each client heals only its own character once, using the native life sync.
            if (Projectile.localAI[0]++ == 0 && Main.netMode != NetmodeID.Server)
            {
                Player me = Main.LocalPlayer;
                if (me.active && !me.dead && !me.ghost && me.team == Wearer.team && !me.InOpposingTeam(Wearer) &&
                    me.WithinRange(Projectile.Center, 480)) me.Heal(8);
            }
            if (Projectile.localAI[0] == 1) Projectile.timeLeft = 180;
            return;
        }
        if (Kind == Echo.Shock)
        {
            if (Projectile.timeLeft <= 68) Projectile.Kill();
            return;
        }
        int id = (int)Projectile.ai[1];
        if ((uint)id >= Main.maxNPCs) { Projectile.Kill(); return; }
        NPC npc = Main.npc[id];
        Projectile.Resize(40, 40);
        if (Kind == Echo.Ray)
        {
            Projectile.velocity = Vector2.UnitY * 36;
            if (Projectile.timeLeft <= 74) Projectile.Kill();
        }
        else
        {
            if (npc.CanBeChasedBy()) Projectile.velocity = (npc.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * (Kind == Echo.Halo ? 19 : 27);
            Projectile.rotation += .5f;
            if (!npc.CanBeChasedBy() || Projectile.localNPCImmunity[id] != 0) Projectile.Kill();
        }
    }

    private static void Blade(Vector2 at, float angle)
    {
        Vector2 axis = angle.ToRotationVector2() * 15;
        Line(at - axis, at + axis, 3, Color.SteelBlue);
        Vector2 corner = at + axis + axis.RotatedBy(2);
        Line(at + axis, corner, 7, Color.Cyan);
        Line(corner, corner - axis, 3, Color.LightBlue);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 at = Projectile.Center;
        switch (Kind)
        {
            case Echo.Sun:
                at.Y -= 60;
                Ring(at, 17, Color.Gold, 5);
                if (Projectile.ai[2] > 0) Ring(at, 26, Color.OrangeRed, 4);
                break;
            case Echo.Reaper:
                int flying = 0;
                foreach (Projectile p in Main.ActiveProjectiles)
                    if (p.owner == Projectile.owner && p.ModProjectile is ExplorationEffect && p.ai[0] == (int)Echo.Scythe)
                        flying |= 1 << (int)p.ai[2];
                for (int i = 0; i < 5; i++)
                    if ((flying & (1 << i)) == 0)
                        Blade(Orbit(Wearer, i), Main.GameUpdateCount * .036f + i * MathHelper.TwoPi / 5);
                break;
            case Echo.Shield:
                for (int i = 0; i < Projectile.ai[2]; i++)
                {
                    Vector2 center = at + (i * MathHelper.TwoPi / 3 + Main.GameUpdateCount * .02f).ToRotationVector2() * 48;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 edge = center + new Vector2(side * 11, -6);
                        Line(center - Vector2.UnitY * 18, edge, 4, Color.Cyan);
                        Line(edge, center + new Vector2(side * 6, 18), 4, Color.DeepSkyBlue);
                    }
                    Line(center + new Vector2(-6, 18), center + new Vector2(6, 18), 4, Color.Cyan);
                }
                break;
            case Echo.Ray: Line(at, at - Vector2.UnitY * 128, 29, Color.Gold); break;
            case Echo.Halo: Ring(at, 19, Color.Orange, 6); break;
            case Echo.Scythe: Blade(at, Projectile.rotation); break;
            case Echo.Shock: Ring(at, Radius, Color.DeepSkyBlue, 9); break;
            case Echo.Pollen:
                if (Projectile.localAI[0] <= 30) Ring(at, Projectile.localAI[0] * 16, Color.GreenYellow * .7f, 4);
                break;
        }
        return false;
    }
}

// Share the extra minion updates for pollen (25%) and Pumpking (12%), preserving each minion's normal update count.
public sealed class PollenFrenzy : ModSystem
{
    private readonly List<(Projectile Shot, int Id, int Updates)> boosted = new();

    public override void PreUpdateProjectiles()
    {
        Span<bool> active = stackalloc bool[Main.maxPlayers];
        active.Clear();
        bool any = false;
        foreach (Projectile p in Main.ActiveProjectiles)
            if ((p.ModProjectile is MaskStrike strike && strike.HastePulse ||
                 p.ModProjectile is ExplorationEffect && p.ai[0] == (int)Echo.Pollen && (int)p.localAI[0] % 4 == 0) &&
                p.owner < Main.maxPlayers &&
                Main.player[p.owner].ownedProjectileCounts[ModContent.ProjectileType<SirenPulse>()] == 0)
                any = active[p.owner] = true;
        if (!any) return;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (!p.minion || p.owner >= Main.maxPlayers || !active[p.owner]) continue;
            boosted.Add((p, p.identity, p.extraUpdates));
            p.extraUpdates += p.MaxUpdates;
        }
    }

    public override void PostUpdateProjectiles()
    {
        foreach (var (p, id, updates) in boosted)
            if (p.active && p.identity == id && p.extraUpdates == 2 * updates + 1) p.extraUpdates = updates;
        boosted.Clear();
    }
}
