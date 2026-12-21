using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightScytheArrow : WyrmPlayerShot
{
    internal const int Reflection = 4;
    private int Mode => (int)Projectile.ai[0];
    internal override bool Derived => Mode is 1 or 3 or Reflection;
    internal override int MarkSoul => Mode == 2 ? 1 : -1;

    public override void SetDefaults()
    {
        Defaults(26, 76, DamageClass.Ranged, -1);
        Projectile.arrow = true;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            Projectile.penetrate = Mode == 2 ? 8 : Mode == 3 ? -1 : 2;
            if (Mode == 3)
                Projectile.timeLeft = 9;
        }
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Glow(1);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        int shooter = (int)Projectile.ai[2] - 1;
        if (Mode == Reflection && Main.netMode == NetmodeID.Server && (uint)shooter < Main.maxPlayers)
            target.PlayerInteraction(shooter);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Local && Mode == 2)
            Cross(Projectile, target);
    }

    internal static void Cross(Projectile arrow, NPC target)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 offset = new(76 * side, -56);
            Projectile.NewProjectile(arrow.GetSource_FromThis(), target.Center + offset,
                -offset / 4, ModContent.ProjectileType<BlightScytheArrow>(),
                arrow.damage / 3, 2, arrow.owner, 3);
        }
    }
}
