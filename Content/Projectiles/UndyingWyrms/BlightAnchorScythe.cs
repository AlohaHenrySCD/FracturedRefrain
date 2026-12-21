using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightAnchorScythe : WyrmPlayerShot
{
    private const int Range = 280;
    private const int Cooldown = 21;
    private uint? lastTrigger;

    public override void SetDefaults()
    {
        Defaults(56, 192, DamageClass.Ranged, -1);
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
        if (Projectile.timeLeft <= 180)
            Projectile.velocity = Vector2.Zero;
        if (Main.netMode != NetmodeID.Server)
        {
            if (Projectile.timeLeft == 180)
                SoundEngine.PlaySound(SoundID.Item71, Projectile.Center);
            Projectile.rotation += .19f;
            Glow(1);
        }
    }

    private bool Covers(Player attacker, NPC target) =>
        (!lastTrigger.HasValue || Main.GameUpdateCount - lastTrigger.Value >= Cooldown) && Projectile.timeLeft <= 180 &&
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
                Vector2 offset = new(0, i == 0 ? -16 : 16);
                Vector2 at = shot.Center + offset;
                Vector2 dir = ((i == 0 ? target : other).Center - at).SafeNormalize(Vector2.UnitY);
                Projectile.NewProjectile(shot.GetSource_FromThis(), at, dir * 23,
                    ModContent.ProjectileType<BlightScytheArrow>(), shot.damage, 3, Main.myPlayer,
                    BlightScytheArrow.Reflection, 0, shot.owner + 1);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Projectile.timeLeft <= 180)
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, Range, WyrmArt.Soul(1) * .28f, 2);
        return true;
    }
}
