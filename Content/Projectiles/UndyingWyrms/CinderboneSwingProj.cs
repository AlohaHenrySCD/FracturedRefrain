using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class CinderboneSwingProj : WyrmPlayerShot
{
    private int Step => (int)Projectile.ai[0];
    private Vector2 Aim => Projectile.ai[1].ToRotationVector2();
    private bool earned, fired;
    private float progress, frozenAt;
    private ulong thaw;
    private Vector2 root, tip;

    internal override int MarkSoul => Step >= 2 ? 0 : -1;

    public override void SetDefaults()
    {
        Defaults(32, 600, DamageClass.Melee, -1);
        Projectile.extraUpdates = 3;
        Projectile.ownerHitCheck = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Step == 2 && progress < .34f ? false : null;

    private Vector2 Blade(float t)
    {
        float phase = Step == 2 ? (t - .34f) / .66f : t;
        float sweep = phase < 0 ? -.12f * phase : .5f - .5f * MathF.Cos(phase * MathHelper.Pi);
        float a = (2 * sweep - 1) * (Step >= 2 ? 2.15f : 1.67f);
        float side = (Aim.X < 0 ? -1 : 1) * (Step == 1 ? -1 : 1);
        Vector2 ellipse = new(MathF.Cos(a), MathF.Sin(a) * side * .82f);
        return ellipse.RotatedBy(Projectile.ai[1]) * (Step >= 2 ? 151 : 114);
    }

    public override void AI()
    {
        if (!Owner.active || Owner.dead || Owner.noItems || Owner.CCed ||
            Owner.HeldItem.type != ModContent.ItemType<CinderboneGreatsword>() ||
            ++Projectile.localAI[0] > Projectile.ai[2])
        {
            Projectile.Kill();
            return;
        }

        progress = Projectile.localAI[0] / Projectile.ai[2];
        Vector2 blade = Blade(progress);
        root = Owner.MountedCenter + blade.SafeNormalize(Aim) * 10;
        tip = root + blade;
        Projectile.Center = (root + tip) * .5f;
        if (Main.netMode != NetmodeID.Server)
        {
            Vector2 visual = Blade(Main.GameUpdateCount < thaw ? frozenAt : progress);
            Owner.ChangeDir(Aim.X < 0 ? -1 : 1);
            Owner.heldProj = Projectile.whoAmI;
            Owner.SetDummyItemTime(2);
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, visual.ToRotation() - MathHelper.PiOver2);
        }

        if (Local && Step == 1 && !fired && progress >= .43f)
        {
            fired = true;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), root, Aim * 19,
                ModContent.ProjectileType<CinderFangSlash>(), Projectile.damage, 4, Projectile.owner);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        WyrmArt.IntersectsLine(targetHitbox, root, tip, Step >= 2 ? 39 : 26);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Local || earned || damageDone <= 0 || target.friendly)
            return;
        earned = true;
        if (Step != 3)
        {
            var state = Owner.GetModPlayer<TriadSoulCorePlayer>();
            state.Fangs = Math.Min(3, state.Fangs + 1);
        }
        if (Step >= 2)
        {
            frozenAt = progress;
            thaw = Main.GameUpdateCount + 3;
            WyrmArt.Burst(tip, WyrmArt.Soul(0), 16);
            WyrmArt.Punch(tip, "Maw", 3);
            SoundEngine.PlaySound(SoundID.Item74, tip);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        float t = Main.GameUpdateCount < thaw ? frozenAt : progress;
        Span<Vector2> path = stackalloc Vector2[15];
        for (int i = 0; i < path.Length; i++)
            path[i] = Owner.MountedCenter + Blade(Math.Max(0, t - i * .022f));
        WyrmStripDrawer.DrawRibbon(path, WyrmArt.Soul(0), Step >= 2 ? 54 : 32);
        Vector2 blade = Blade(t);
        DrawItem(Owner.MountedCenter + blade.SafeNormalize(Aim) * 10,
            blade.ToRotation() + MathHelper.PiOver4, new Vector2(.1f, .9f), blade.Length() / 74);
        return false;
    }
}
