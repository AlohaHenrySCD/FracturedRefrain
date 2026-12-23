using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedStardust : ModProjectile
{
    private const int Lifetime = 12;
    private bool resolving;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 2;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = Lifetime;
    }

    internal static void Scatter(Projectile source, NPC direct, int sourceDamage, int radius, int percent)
    {
        if (source.owner != Main.myPlayer)
            return;

        Vector2 point = direct.Hitbox.ClosestPointInRect(source.Center);
        int primary = Root(direct);
        int first = Nearest(point, radius, primary, -1);
        int second = first < 0 ? -1 : Nearest(point, radius, primary, Root(Main.npc[first]));
        int damage = Math.Max(1, sourceDamage * percent / 100);
        int index = Projectile.NewProjectile(source.GetSource_FromThis(), point, Vector2.Zero,
            ModContent.ProjectileType<StitchedStardust>(), damage, 0f, source.owner, radius, first + 1, second + 1);
        if (first < 0 || index >= Main.maxProjectiles || !Main.projectile[index].active ||
            Main.projectile[index].ModProjectile is not StitchedStardust burst)
            return;

        // Resolve both hits now while the selected entities still occupy their slots.
        // The remaining lifetime is visual only. Each hit rolls its own defense and crit.
        burst.resolving = true;
        burst.Projectile.Damage();
        burst.resolving = false;
    }

    private static int Root(NPC npc)
    {
        if ((uint)npc.realLife < Main.maxNPCs)
            return npc.realLife;

        // Eater segments each have their own HP. Follow the current chain, including
        // the freshly killed segment, so this impact cannot splash down the same worm.
        for (int i = 0; i < Main.maxNPCs && npc.type is NPCID.EaterofWorldsTail or NPCID.EaterofWorldsBody; i++)
        {
            int previous = (int)npc.ai[1];
            if ((uint)previous >= Main.maxNPCs ||
                Main.npc[previous].type is not (NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody))
                break;
            npc = Main.npc[previous];
        }
        return npc.whoAmI;
    }

    private static int Nearest(Vector2 point, int radius, int primary, int exclude)
    {
        int best = -1;
        float nearest = radius * radius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy())
                continue;
            Vector2 contact = npc.Hitbox.ClosestPointInRect(point);
            float distance = Vector2.DistanceSquared(point, contact);
            if (distance > nearest)
                continue;
            int root = Root(npc);
            if (root == primary || root == exclude || !Collision.CanHitLine(point, 1, 1, contact, 1, 1))
                continue;
            nearest = distance;
            best = npc.whoAmI;
        }
        return best;
    }

    public override bool? CanDamage() => resolving ? null : false;
    public override bool CanHitPvp(Player target) => false;
    public override bool? CanCutTiles() => false;

    public override bool? CanHitNPC(NPC target) =>
        (target.whoAmI + 1 == Projectile.ai[1] || target.whoAmI + 1 == Projectile.ai[2]) ? null : false;

    public override void ModifyDamageHitbox(ref Rectangle hitbox) => hitbox.Inflate((int)Projectile.ai[0], (int)Projectile.ai[0]);

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server || Projectile.timeLeft != Lifetime)
            return;

        float radius = Projectile.ai[0];
        for (int i = 0; i < 8; i++)
        {
            Vector2 dir = (i * MathHelper.PiOver4 + Projectile.identity).ToRotationVector2();
            Dust.NewDustPerfect(Projectile.Center + dir * 4f, i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold,
                dir * (radius / Lifetime), 100, default, 0.85f).noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (ModVfxAssets.TryGet(ModVfxAssets.ShockwaveRing, out Texture2D ring))
        {
            float remain = Projectile.timeLeft / (float)Lifetime;
            float opacity = Projectile.owner == Main.myPlayer ? 0.65f : 0.24f;
            float scale = 2f * Projectile.ai[0] * (1f - 0.8f * remain * remain) / ring.Width;
            Main.EntitySpriteDraw(ring, Projectile.Center - Main.screenPosition, null,
                new Color(120, 225, 246, 0) * (remain * opacity), 0f, ring.Size() / 2f, scale, SpriteEffects.None);
        }
        return false;
    }
}
