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
    private bool earned;
    private float progress;
    private Vector2 root, tip;

    internal override int MarkSoul => Step >= 2 ? 0 : -1;

    public override void SetDefaults()
    {
        Defaults(32, 600, DamageClass.Melee, -1);
        Projectile.extraUpdates = 3;
        Projectile.ownerHitCheck = true;
    }

    public override bool ShouldUpdatePosition() => false;

    private Vector2 Blade(float t)
    {
        float sweep = .5f - .5f * MathF.Cos(t * MathHelper.Pi);
        float a = (2 * sweep - 1) * (Step >= 2 ? 2.15f : 1.67f);
        float side = (Aim.X < 0 ? -1 : 1) * (Step == 1 ? -1 : 1);
        Vector2 ellipse = new(MathF.Cos(a), MathF.Sin(a) * side * .82f);
        return ellipse.RotatedBy(Projectile.ai[1]) * (Step == 3 ? 260 : Step == 2 ? 205 : 165);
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

        if (Projectile.localAI[0] == 1)
            Projectile.timeLeft = (int)Projectile.ai[2];
        progress = Projectile.localAI[0] / Projectile.ai[2];
        Vector2 blade = Blade(progress);
        root = Owner.MountedCenter + blade.SafeNormalize(Aim) * 10;
        tip = root + blade;
        Projectile.Center = (root + tip) * .5f;
        if (Main.netMode != NetmodeID.Server)
        {
            Owner.ChangeDir(Aim.X < 0 ? -1 : 1);
            Owner.heldProj = Projectile.whoAmI;
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, blade.ToRotation() - MathHelper.PiOver2);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        WyrmArt.IntersectsLine(targetHitbox, root, tip, Step == 3 ? 90 : Step == 2 ? 52 : 36);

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
            WyrmArt.Burst(tip, WyrmArt.Soul(0), 16);
            WyrmArt.Punch(tip, "Maw", 3);
            SoundEngine.PlaySound(SoundID.Item74, tip);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 blade = tip - root;
        float angle = blade.ToRotation();
        Color soul = WyrmArt.Soul(0);
        bool flip = (Aim.X < 0) != (Step == 1);
        WyrmStripDrawer.DrawSlash(root, blade.Length(), angle, .92f, soul, flip);
        WyrmStripDrawer.DrawSlash(root, blade.Length() * .92f, angle, .78f, Color.Orange * .85f, flip);

        Span<Vector2> path = stackalloc Vector2[15];
        for (int i = 0; i < path.Length; i++)
        {
            Vector2 past = Blade(Math.Max(0, progress - i * .022f));
            path[i] = Owner.MountedCenter + past + past.SafeNormalize(Aim) * 10;
        }
        WyrmStripDrawer.DrawRibbon(path, soul, Step == 3 ? 62 : Step == 2 ? 48 : 36);
        WyrmArt.Light("SoulStar", tip, Color.Gold, angle, Step >= 2 ? .88f : .62f);
        DrawItem(root, angle + MathHelper.PiOver4, new Vector2(.1f, .9f),
            Step == 3 ? 1.78f : Step == 2 ? 1.62f : 1.45f);
        return false;
    }
}
