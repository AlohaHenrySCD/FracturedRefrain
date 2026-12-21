using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class BlightScytheArrow : WyrmPlayerShot
{
    internal const int Seeker = 1, Slash = 2, Reflection = 3;
    private int Mode => (int)Projectile.ai[0];
    internal override bool Derived => Mode != 0;
    internal override int MarkSoul => Mode is 0 or Slash ? 1 : -1;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 7;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Defaults(26, 76, DamageClass.Ranged, -1);
        Projectile.arrow = true;
    }

    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0)
        {
            Projectile.penetrate = Mode == 0 ? 6 : Mode == Slash ? -1 : 2;
            if (Mode == Slash)
                Projectile.timeLeft = 9;
        }
        if (Mode == Seeker)
            Home(26, .065f, 540, (int)Projectile.ai[1] - 1);
        else if (Mode == Reflection)
            Home(30, .11f, 640, (int)Projectile.ai[1] - 1);
        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Glow(1);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Mode == Slash ? WyrmArt.IntersectsLine(targetHitbox, Projectile.Center - Projectile.velocity,
            Projectile.Center + Projectile.velocity, 52) : null;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        int shooter = (int)Projectile.ai[2] - 1;
        if (Mode == Reflection && Main.netMode == NetmodeID.Server && (uint)shooter < Main.maxPlayers)
            target.PlayerInteraction(shooter);
    }

    internal static void Cross(IEntitySource source, Player player, int damage)
    {
        Vector2 cursor = player.Center + WyrmArt.Limit(Main.MouseWorld - player.Center, 1500);
        Vector2 focus = cursor;
        float distance = 240;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy() || !npc.WithinRange(cursor, distance))
                continue;
            distance = npc.Distance(cursor);
            focus = npc.Center + WyrmArt.Limit(npc.velocity * 4, 128);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 offset = new(122 * side, -88);
            Projectile.NewProjectile(source, focus + offset, -offset / 4, ModContent.ProjectileType<BlightScytheArrow>(),
                damage * 3 / 2, 2, player.whoAmI, Slash);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color soul = WyrmArt.Soul(1);
        Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        if (Mode != Slash)
        {
            WyrmStripDrawer.DrawTrail(Projectile, soul, Mode == 0 ? 32 : 20);
            Vector2 tip = Projectile.Center + dir * 24;
            WyrmArt.Light("SoftGlow", tip, soul * .9f, 0, Mode == 0 ? .82f : .58f);
            WyrmArt.Light("SoulStar", tip, Color.White, Projectile.rotation, Mode == 0 ? .42f : .28f);
            var tex = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White,
                Projectile.rotation, tex.Size() * .5f, Mode == 0 ? 1.28f : 1.04f, Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
            return false;
        }

        float fade = MathHelper.Clamp(Projectile.timeLeft / 3f, 0, 1);
        // Run the tangent of each blade along its diagonal hit line.
        Vector2 normal = new(-dir.Y, dir.X);
        if (dir.X < 0)
            normal = -normal;
        WyrmStripDrawer.DrawSlash(Projectile.Center - normal * 42, 42, normal.ToRotation(), 2.35f,
            soul * fade, dir.X < 0);
        WyrmArt.Light("SoulStar", Projectile.Center, Color.White * fade, Projectile.rotation,
            Projectile.timeLeft is 4 or 5 ? 1.15f : .45f);
        return false;
    }
}
