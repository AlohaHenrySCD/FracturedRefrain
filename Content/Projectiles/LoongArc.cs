using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class LoongArc : ModProjectile
{
    // ai[0..1] is the source point. Signed one-based target: positive magic, negative ranged.
    private int Target => (int)System.MathF.Abs(Projectile.ai[2]) - 1;

    internal static void Discharge(Projectile source, float radius, int damage, int exclude = -1)
    {
        if (source.owner != Main.myPlayer)
            return;

        NPC first = null, second = null;
        float nearest = radius * radius, next = nearest;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            float distance = npc.DistanceSQ(source.Center);
            if (npc.whoAmI == exclude || distance > next || !npc.CanBeChasedBy(source)
                || !Collision.CanHitLine(source.Center, 1, 1, npc.Center, 1, 1))
                continue;

            if (distance < nearest)
            {
                (second, next) = (first, nearest);
                (first, nearest) = (npc, distance);
            }
            else
                (second, next) = (npc, distance);
        }

        Fire(first);
        Fire(second);

        void Fire(NPC npc)
        {
            if (npc == null)
                return;

            int id = (npc.whoAmI + 1) * (source.DamageType == DamageClass.Magic ? 1 : -1);
            Projectile.NewProjectile(source.GetSource_FromThis(), npc.Center, Vector2.Zero,
                ModContent.ProjectileType<LoongArc>(), damage, 1f, source.owner, source.Center.X, source.Center.Y, id);
        }
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.friendly = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 8;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        Projectile.DamageType = Projectile.ai[2] > 0 ? DamageClass.Magic : DamageClass.Ranged;
        if (Target >= 0 && Target < Main.maxNPCs && Main.npc[Target].active)
            Projectile.Center = Main.npc[Target].Center;
    }

    public override bool? CanHitNPC(NPC target) => target.whoAmI == Target ? null : false;

    public override bool PreDraw(ref Color lightColor)
    {
        DrawArc(new Vector2(Projectile.ai[0], Projectile.ai[1]), Projectile.Center, Projectile.timeLeft / 8f);
        lightColor = Color.White * (Projectile.timeLeft / 8f);
        return true;
    }

    internal static void DrawArc(Vector2 start, Vector2 end, float opacity, float width = 2f)
    {
        Vector2 normal = (end - start).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
        int count = 1 + (int)(Vector2.Distance(start, end) / 14f);
        Vector2 previous = start;
        for (int i = 1; i <= count; i++)
        {
            Vector2 point = Vector2.Lerp(start, end, i / (float)count);
            if (i != count)
                point += normal * (7f * System.MathF.Sin(i * 17f + Main.GameUpdateCount / 2));

            Vector2 line = point - previous;
            DrawLine(width + 5f, Color.Turquoise * 0.4f);
            DrawLine(width, Color.AliceBlue);
            void DrawLine(float thickness, Color color) =>
                Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, previous - Main.screenPosition,
                    new Rectangle(0, 0, 1, 1), color * opacity, line.ToRotation(), new Vector2(0, 0.5f),
                    new Vector2(line.Length() + 1, thickness), SpriteEffects.None);

            previous = point;
        }
    }
}
