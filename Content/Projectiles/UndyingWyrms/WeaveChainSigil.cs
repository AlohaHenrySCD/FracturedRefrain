using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class WeaveChainSigil : WyrmPlayerShot
{
    // ai[0] is the orbit slot, ai[1] the owner's staff identity. On collapse ai[1..2] become the focus.
    private bool Collapsing => Projectile.ai[0] >= 3;
    private bool Leader => Projectile.ai[0] == 3;
    private Vector2 Focus => new(Projectile.ai[1], Projectile.ai[2]);
    private WeaveboneStaffHoldout staff;
    internal override int MarkSoul => 2;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;

    public override void SetDefaults()
    {
        Defaults(48, 90, DamageClass.Magic, 10);
        Projectile.netImportant = true;
    }

    internal static bool Any(Player player)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.ModProjectile is WeaveChainSigil { Collapsing: false })
                return true;
        return false;
    }

    internal static void Open(Projectile holdout, Vector2 focus)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == holdout.owner && p.ModProjectile is WeaveChainSigil { Collapsing: false })
                p.Kill();
        for (int i = 0; i < 3; i++)
            Projectile.NewProjectile(holdout.GetSource_FromThis(), focus, Vector2.Zero,
                ModContent.ProjectileType<WeaveChainSigil>(), holdout.damage, holdout.knockBack,
                holdout.owner, i, holdout.identity);
    }

    internal static bool Collapse(Player player, Vector2 focus)
    {
        var state = player.GetModPlayer<TriadSoulCorePlayer>();
        if (state.CollapseCooldown > 0)
            return false;
        bool found = false;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.ModProjectile is not WeaveChainSigil { Collapsing: false })
                continue;
            p.ai[0] = found ? 4 : 3;
            p.ai[1] = focus.X;
            p.ai[2] = focus.Y;
            p.netUpdate = true;
            found = true;
        }
        if (found)
            state.CollapseCooldown = 90;
        return found;
    }

    public override void AI()
    {
        if (!Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }
        if (Collapsing)
        {
            if (Projectile.localAI[0]++ == 0)
            {
                Projectile.netUpdate = Local;
                Projectile.timeLeft = 15;
                Projectile.localNPCHitCooldown = -1;
                System.Array.Clear(Projectile.localNPCImmunity);
                if (Leader && Main.netMode != NetmodeID.Server)
                {
                    SoundEngine.PlaySound(SoundID.Item105, Focus);
                    WyrmArt.Burst(Focus, WyrmArt.Soul(2), 32);
                }
            }
            Projectile.Center = Vector2.Lerp(Projectile.Center, Focus, .52f);
            return;
        }
        if (staff != null && (!staff.Projectile.active || staff.Projectile.ModProjectile != staff))
            staff = null;
        if (staff == null && Projectile.timeLeft >= 80)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
                if (p.owner == Projectile.owner && p.identity == Projectile.ai[1] &&
                    p.ModProjectile is WeaveboneStaffHoldout held)
                {
                    staff = held;
                    break;
                }
        }
        if (staff != null)
        {
            Projectile.timeLeft = 90;
            Projectile.Center = staff.Vertex((int)Projectile.ai[0]);
        }
        Projectile.rotation += .055f;
    }

    public override bool? CanDamage() =>
        (Collapsing ? Leader && Projectile.timeLeft >= 12 : staff != null) ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= Collapsing ? 4.5f : staff.Power;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Collapsing ? WyrmArt.Band(targetHitbox, Focus, 0, 680) :
            staff != null && WyrmArt.IntersectsLine(targetHitbox, Projectile.Center, staff.Center, 24);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color soul = WyrmArt.Soul(2);
        if (Collapsing)
        {
            float t = 1 - Projectile.timeLeft / 15f;
            if (Leader)
            {
                WyrmStripDrawer.DrawRing(Focus, 340 * (1 - (1 - t) * (1 - t)), 20 * (1 - t), soul * (1 - t));
                WyrmArt.Core(Focus, soul, t * 4, 2 * (1 - t));
            }
            return t < .3f;
        }
        if (staff != null)
            WyrmStripDrawer.DrawBeam(Projectile.Center, staff.Center, soul, 18 * staff.Power, 1, false);
        WyrmArt.Core(Projectile.Center, soul, Projectile.rotation, .7f);
        return true;
    }

    public override void PostDraw(Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && !Collapsing)
            WyrmArt.Light("SoulStar", Projectile.Center, Color.Lavender, -Projectile.rotation, .46f);
    }
}
