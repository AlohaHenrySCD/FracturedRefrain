using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightAnchorScythe : WyrmPlayerShot
{
    private const int Range = 280;
    private const int Cooldown = 22;
    private uint? lastTrigger;

    public override void SetDefaults()
    {
        Defaults(56, 360, DamageClass.Ranged, -1);
        Projectile.netImportant = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (!Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }
        int index = (int)Projectile.ai[0] - 1;
        NPC target = (uint)index < Main.maxNPCs ? Main.npc[index] : null;
        if (target == null || !target.CanBeChasedBy(Projectile) || !target.WithinRange(Owner.Center, 2200))
        {
            // Catch the first foe in the flight path, then hunt even if the throw missed.
            target = Nearest(Projectile.Center, Projectile.timeLeft > 348 ? 68 : 1600);
            if (target == null && Projectile.timeLeft <= 348)
                target = Nearest(Owner.Center, 1600);
            int next = target?.whoAmI + 1 ?? 0;
            if (Projectile.ai[0] != next)
            {
                Projectile.ai[0] = next;
                Projectile.netUpdate = Local;
            }
        }
        if (target != null)
            Projectile.velocity = WyrmArt.Limit(target.Center - Projectile.Center, 55);
        else if (Projectile.timeLeft <= 348)
            Projectile.velocity = WyrmArt.Limit((Owner.Center - Vector2.UnitY * 80 - Projectile.Center) * .2f, 36);
        if (Main.netMode != NetmodeID.Server)
        {
            if (Projectile.timeLeft == 348)
                SoundEngine.PlaySound(SoundID.Item71, Projectile.Center);
            Projectile.rotation += .19f;
            Glow(1);
        }
    }

    private bool Covers(Player attacker, NPC target) =>
        (!lastTrigger.HasValue || Main.GameUpdateCount - lastTrigger.Value >= Cooldown) &&
        (Owner == attacker || Owner.team == attacker.team && (Owner.team != 0 || !Owner.hostile && !attacker.hostile)) &&
        target.WithinRange(Projectile.Center, Range);

    internal static bool TryRequest(Player attacker, NPC target)
    {
        bool found = false;
        foreach (Player p in Main.ActivePlayers)
        {
            if (p.ownedProjectileCounts[ModContent.ProjectileType<BlightAnchorScythe>()] == 0)
                continue;
            foreach (Projectile shot in Main.ActiveProjectiles)
                if (shot.ModProjectile is BlightAnchorScythe anchor && anchor.Covers(attacker, target))
                {
                    found = true;
                    // In single player Refract consumes the cooldown directly.
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        anchor.lastTrigger = Main.GameUpdateCount;
                }
            break;
        }
        return found;
    }

    internal static void Refract(Player attacker, NPC target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        foreach (Projectile shot in Main.ActiveProjectiles)
        {
            if (shot.ModProjectile is not BlightAnchorScythe anchor || !anchor.Covers(attacker, target))
                continue;
            anchor.lastTrigger = Main.GameUpdateCount;
            NPC other = anchor.Nearest(shot.Center, 600, target.whoAmI) ?? target;
            for (int i = 0; i < 2; i++)
            {
                NPC victim = i == 1 ? other : target;
                Vector2 at = shot.Center + ((i == 0 ? -.6f : .6f) * MathHelper.Pi).ToRotationVector2() * 88;
                Vector2 dir = (victim.Center - at).SafeNormalize(Vector2.UnitY);
                Projectile.NewProjectile(shot.GetSource_FromThis(), at, dir * 30,
                    ModContent.ProjectileType<BlightScytheArrow>(), shot.damage, 3, Main.myPlayer,
                    BlightScytheArrow.Reflection, victim.whoAmI + 1, shot.owner + 1);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        WyrmStripDrawer.DrawRing(Projectile.Center, Range, 2.6f, WyrmArt.Soul(1) * .22f);
        WyrmArt.Core(Projectile.Center, WyrmArt.Soul(1) * .7f, -Projectile.rotation * .5f, .88f);
        return true;
    }
}
