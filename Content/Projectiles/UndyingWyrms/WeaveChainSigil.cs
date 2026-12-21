using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class WeaveChainSigil : WyrmPlayerShot
{
    private bool Collapsing => Projectile.ai[0] == 1;
    private readonly Vector2[] nodes = new Vector2[3];
    private int count;
    private bool leader, started;

    internal override int MarkSoul => 2;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;

    public override void SetDefaults()
    {
        Defaults(48, 600, DamageClass.Magic, 18);
        Projectile.netImportant = true;
    }

    // The oldest sigil owns every edge so touching a vertex cannot double hit.
    internal static int Collect(int owner, Span<int> sorted, bool collapsing = false)
    {
        int n = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != owner || p.ModProjectile is not WeaveChainSigil sigil ||
                sigil.Collapsing != collapsing || n == sorted.Length)
                continue;
            int j = n++;
            while (j > 0 && Main.projectile[sorted[j - 1]].ai[1] > p.ai[1])
            {
                sorted[j] = sorted[j - 1];
                j--;
            }
            sorted[j] = p.whoAmI;
        }
        return n;
    }

    internal static bool Any(Player player) => Collect(player.whoAmI, stackalloc int[1]) > 0;

    internal static void Place(Projectile staff, Vector2 cursor)
    {
        Span<int> ids = stackalloc int[3];
        if (Collect(staff.owner, ids) == 3)
            Main.projectile[ids[0]].Kill();
        var state = Main.player[staff.owner].GetModPlayer<TriadSoulCorePlayer>();
        Projectile.NewProjectile(staff.GetSource_FromThis(), cursor, Vector2.Zero,
            ModContent.ProjectileType<WeaveChainSigil>(), staff.damage, staff.knockBack,
            staff.owner, 0, ++state.SigilSequence);
    }

    internal static void Collapse(Player player)
    {
        Span<int> ids = stackalloc int[3];
        int n = Collect(player.whoAmI, ids);
        for (int i = 0; i < n; i++)
        {
            Projectile p = Main.projectile[ids[i]];
            p.ai[0] = 1;
            p.ai[2] = i == 0 ? n : 0;
            p.netUpdate = true;
        }
    }

    public override void AI()
    {
        if (!Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }
        Span<int> ids = stackalloc int[3];
        count = Collect(Projectile.owner, ids, Collapsing);
        leader = Collapsing ? Projectile.ai[2] > 0 : count > 0 && ids[0] == Projectile.whoAmI;
        if (leader)
            for (int i = 0; i < count; i++)
                nodes[i] = Main.projectile[ids[i]].Center;

        if (Collapsing && !started)
        {
            started = true;
            // Projectile.Update clears flags set by Item.Shoot before running AI.
            Projectile.netUpdate = Local;
            Projectile.timeLeft = 16;
            Projectile.localNPCHitCooldown = -1;
            Array.Clear(Projectile.localNPCImmunity);
            if (Main.netMode != NetmodeID.Server)
            {
                if (leader)
                    SoundEngine.PlaySound(SoundID.Item105, Projectile.Center);
                WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(2), 20);
            }
        }
        if (Main.netMode != NetmodeID.Server)
            Projectile.rotation += Collapsing ? .24f : .045f;
    }

    public override bool? CanDamage() => leader && count > 0 && (!Collapsing || Projectile.timeLeft >= 12)
        ? null : false;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Collapsing)
            modifiers.SourceDamage *= count switch { 1 => 3, 2 => 5, _ => 8 };
    }

    private static float Side(Vector2 a, Vector2 b, Vector2 p) =>
        (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (count == 1)
            return Collapsing ? WyrmArt.Band(targetHitbox, nodes[0], 0, 340) : projHitbox.Intersects(targetHitbox);
        for (int i = 0; i < (count == 2 ? 1 : count); i++)
            if (WyrmArt.IntersectsLine(targetHitbox, nodes[i], nodes[(i + 1) % count], Collapsing ? 68 : 15))
                return true;
        if (!Collapsing || count != 3 || Math.Abs(Side(nodes[0], nodes[1], nodes[2])) < 1)
            return false;
        Vector2 p = targetHitbox.Center.ToVector2();
        float a = Side(nodes[0], nodes[1], p), b = Side(nodes[1], nodes[2], p), c = Side(nodes[2], nodes[0], p);
        return a >= 0 && b >= 0 && c >= 0 || a <= 0 && b <= 0 && c <= 0;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color soul = WyrmArt.Soul(2);
        if (leader && count == 1 && Collapsing)
            WyrmStripDrawer.DrawRing(Projectile.Center, 170 * (1 - Projectile.timeLeft / 16f), 15, soul);
        if (leader && count >= 2)
            for (int i = 0; i < (count == 2 ? 1 : count); i++)
                WyrmStripDrawer.DrawBeam(nodes[i], nodes[(i + 1) % count], soul, Collapsing ? 38 : 8, 1, false);
        return true;
    }
}
