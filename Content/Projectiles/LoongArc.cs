using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class LoongArc : ModProjectile
{
    // Signed one-based target. The second range is for summon (+) and generic (-) hits.
    private int Encoded => (int)System.MathF.Abs(Projectile.ai[2]) - 1;
    private int Target => Encoded % Main.maxNPCs;
    private bool Bonus => Encoded >= Main.maxNPCs;

    private const int Lifetime = 14;
    // Stagger rifle hits so four projectiles cannot resolve in a single update.
    private int ImpactTime => !Bonus && Projectile.ai[2] < 0 ? Lifetime - 2 : Lifetime;
    // Only the owner creates the next projectile. Other peers receive each arc via vanilla sync.
    private HashSet<int> visited;

    internal static void Chain(Projectile source, NPC hit, HashSet<int> visited = null)
    {
        if (source.owner != Main.myPlayer)
            return;
        visited ??= new HashSet<int>();
        visited.Add(hit.whoAmI);
        if (visited.Count > 4)
            return;

        NPC next = Nearest(source, hit.Center, 240f, visited);
        if (next == null)
            return;
        int damage = System.Math.Max(1, (int)System.MathF.Round(source.damage * 0.85f));
        int index = Fire(source, hit.Center, next, damage, false);
        if (index < Main.maxProjectiles && Main.projectile[index].ModProjectile is LoongArc arc)
            arc.visited = visited;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (visited != null)
            Chain(Projectile, target, visited);
    }

    internal static void Discharge(Projectile source, float radius, int damage)
    {
        if (source.owner != Main.myPlayer)
            return;
        NPC first = Nearest(source, source.Center, radius);
        if (first == null)
            return;
        Fire(source, source.Center, first, damage, true);
        NPC second = Nearest(source, source.Center, radius, exclude: first.whoAmI);
        if (second != null)
            Fire(source, source.Center, second, damage, true);
    }

    internal static void Splash(Projectile whip, NPC hit)
    {
        NPC next = Nearest(whip, hit.Center, 192f, exclude: hit.whoAmI);
        if (next != null)
            Projectile.NewProjectile(whip.GetSource_FromThis(), next.Center, Vector2.Zero,
                ModContent.ProjectileType<LoongArc>(), System.Math.Max(1, whip.damage / 3), 0,
                whip.owner, hit.Center.X, hit.Center.Y, Main.maxNPCs + next.whoAmI + 1);
    }

    // The pulse already covers its whole disk. Chain to two enemies beyond it, once each.
    internal static void CounterChain(Projectile pulse, NPC hit, int radius)
    {
        var visited = new HashSet<int> { hit.whoAmI };
        foreach (NPC npc in Main.ActiveNPCs)
            if (Vector2.DistanceSquared(pulse.Center, npc.Hitbox.ClosestPointInRect(pulse.Center)) <= radius * radius)
                visited.Add(npc.whoAmI);

        Vector2 start = hit.Center;
        for (int jump = 1; jump <= 2; jump++)
        {
            NPC next = Nearest(pulse, start, 320f, visited);
            if (next == null)
                break;
            Projectile.NewProjectile(pulse.GetSource_FromThis(), next.Center, Vector2.Zero,
                ModContent.ProjectileType<LoongArc>(), pulse.damage >> jump, 1, pulse.owner, start.X, start.Y,
                -(Main.maxNPCs + next.whoAmI + 1));
            visited.Add(next.whoAmI);
            start = next.Center;
        }
    }

    internal static void Infuse(Player player, NPC hit)
    {
        NPC next = Nearest(player, hit.Center, 192f, exclude: hit.whoAmI);
        Vector2 start = hit.Center;
        if (next == null)
        {
            if (!hit.CanBeChasedBy(player))
                return;
            next = hit;
            start.Y -= 54;
        }
        Projectile.NewProjectile(player.GetSource_Misc("ThunderInfusion"), next.Center, Vector2.Zero,
            ModContent.ProjectileType<LoongArc>(), 12, 0, player.whoAmI, start.X, start.Y,
            -(Main.maxNPCs + next.whoAmI + 1));
    }

    private static NPC Nearest(Entity source, Vector2 start, float radius, HashSet<int> visited = null, int exclude = -1)
    {
        NPC best = null;
        float nearest = radius * radius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            float distance = npc.DistanceSQ(start);
            if (distance > nearest || npc.whoAmI == exclude || visited?.Contains(npc.whoAmI) == true ||
                !npc.CanBeChasedBy(source) || !Collision.CanHitLine(start, 1, 1, npc.Center, 1, 1))
                continue;
            best = npc;
            nearest = distance;
        }
        return best;
    }

    private static int Fire(Projectile source, Vector2 start, NPC target, int damage, bool magic) =>
        Projectile.NewProjectile(source.GetSource_FromThis(), target.Center, Vector2.Zero,
            ModContent.ProjectileType<LoongArc>(), damage, 1f, source.owner, start.X, start.Y,
            (target.whoAmI + 1) * (magic ? 1 : -1));

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.friendly = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.timeLeft = Lifetime;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        Projectile.DamageType = Bonus
            ? (Projectile.ai[2] > 0 ? DamageClass.Summon : DamageClass.Generic)
            : (Projectile.ai[2] > 0 ? DamageClass.Magic : DamageClass.Ranged);
        if (Target >= 0 && Target < Main.maxNPCs && Main.npc[Target].active)
            Projectile.Center = Main.npc[Target].Center;

        if (Main.netMode != NetmodeID.Server && Projectile.timeLeft == ImpactTime)
        {
            for (int i = 0; i < 5; i++)
                Dust.NewDustPerfect(Projectile.Center, DustID.Electric, Main.rand.NextVector2CircularEdge(3f, 3f),
                    Scale: 1.1f).noGravity = true;
            SoundEngine.PlaySound(SoundID.Item93 with { Volume = 0.22f, Pitch = 0.35f, MaxInstances = 3 }, Projectile.Center);
        }
    }

    public override bool? CanDamage() => Projectile.timeLeft > ImpactTime ? false : null;

    public override bool? CanHitNPC(NPC target) => target.whoAmI == Target ? null : false;

    public override bool PreDraw(ref Color lightColor)
    {
        float fade = System.Math.Min(1f, Projectile.timeLeft / 9f);
        DrawArc(new Vector2(Projectile.ai[0], Projectile.ai[1]), Projectile.Center, fade, Projectile.ai[2] > 0 ? 2f : 3f);
        return false;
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
                point += normal * (8f * System.MathF.Sin(i * 15.1f + Main.GameUpdateCount / 3 % 256));

            Vector2 line = point - previous;
            // Premultiplied alpha with zero source alpha adds light without changing the batch state.
            DrawLine(width + 11f, new Color(15, 95, 220, 0) * 0.35f);
            DrawLine(width + 4f, new Color(40, 215, 255, 0) * 0.72f);
            DrawLine(width, new Color(255, 255, 255, 0));
            void DrawLine(float thickness, Color color) =>
                Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, previous - Main.screenPosition,
                    new Rectangle(0, 0, 1, 1), color * opacity, line.ToRotation(), new Vector2(0, 0.5f),
                    new Vector2(line.Length() + 1, thickness), SpriteEffects.None);

            previous = point;
        }
    }
}
