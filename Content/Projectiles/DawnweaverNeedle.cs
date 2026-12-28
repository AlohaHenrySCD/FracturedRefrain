using Microsoft.Xna.Framework;
using FracturedRefrain.Content.Items.Weapons;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed partial class DawnweaverNeedle : ModProjectile
{
    internal const float Speed = 16f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 12;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.friendly = Projectile.ignoreWater = Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.penetrate = 1;
        Projectile.extraUpdates = 2;
        Projectile.timeLeft = 48; // 48 updates at one tile per update.
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Projectile.owner == Main.myPlayer)
            DawnweaversShears.ApplyRangedStats(Projectile, Main.player[Projectile.owner]);
    }

    public override bool? CanHitNPC(NPC target) =>
        Projectile.ai[1] > 0 && target.whoAmI + 1 != Projectile.ai[1] ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Projectile.ai[1] > 0 ? true : null;

    public override void AI()
    {
        if (Projectile.timeLeft == 48)
            Projectile.timeLeft -= (int)Projectile.ai[2];
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Projectile.timeLeft == 48 - Projectile.ai[2])
            SoundEngine.PlaySound(SoundID.Item5 with { Pitch = 0.32f, Volume = 0.55f }, Projectile.Center);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner != Main.myPlayer || !DawnweaverHoldout.Valid(target))
            return;
        // Bind only to the exact holdout that launched this needle.
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner == Projectile.owner && p.identity == (int)Projectile.ai[0] &&
                p.ModProjectile is DawnweaverHoldout holdout)
            {
                holdout.AddStitch(target, target.Hitbox.ClosestPointInRect(Projectile.Center));
                return;
            }
        }
    }
}
