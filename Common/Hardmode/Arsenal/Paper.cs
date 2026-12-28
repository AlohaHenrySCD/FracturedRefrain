using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.Graphics;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class ThousandFolio : ArsenalWeapon
{
    public override void SetDefaults() => Equip<FolioCut>(DamageClass.Melee, 242, 15, rarity: ItemRarityID.Cyan);

    public override void ModifyHitNPC(Player player, NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.FinalDamage *= .3f;

    public override void AddRecipes()
    {
        Paper().AddIngredient<UniversalRoar>().Register();
        Paper().AddIngredient<LooseCover>().Register();
    }

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Projectile.NewProjectile(source, pos, v, Item.shoot, damage, kb, player.whoAmI);
        int page = ModContent.ProjectileType<FolioReplay>();
        // A flying blade and its bookmark have independent lifetimes. Sort the
        // surviving bookmarks by age, never by their reusable projectile slots.
        Span<int> cuts = stackalloc int[6];
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != page || p.ai[0] != 0) continue;
            int index = count++;
            while (index > 0 && Main.projectile[cuts[index - 1]].timeLeft > p.timeLeft)
            {
                cuts[index] = cuts[index - 1];
                index--;
            }
            cuts[index] = p.whoAmI;
            if (count == cuts.Length - 1) break;
        }
        int slot = Projectile.NewProjectile(source, pos, Vector2.Zero, page, (int)(damage * 1.65f), kb,
            player.whoAmI, 0, v.ToRotation(), count);
        if ((uint)slot >= Main.maxProjectiles || count < cuts.Length - 1) return;
        cuts[count] = slot;
        Vector2 focus = Main.MouseWorld;
        for (int i = 0; i < cuts.Length; i++)
        {
            Projectile p = Main.projectile[cuts[i]];
            p.ai[0] = 7 + 4 * i;
            p.ai[2] = i;
            p.velocity = (focus - p.Center).SafeNormalize(p.ai[1].ToRotationVector2()) * 38;
            p.netUpdate = true;
        }
    }
}

public sealed class FolioCut : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 42, 20);
    public override void AI()
    {
        Projectile.rotation += .31f * Projectile.direction;
        Projectile.scale = 1.18f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 tip = Projectile.Center;
        Vector2 wing = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * 18;
        for (int side = -1; side <= 1; side += 2)
            Streak(tip + wing * side - Projectile.velocity * 2, tip, 13, PaperInk.Teal, .6f);
        return DrawCentered(Color.Lerp(lightColor, Color.White, .54f));
    }
}

// Draw only the pages actually turning (normally at most two). The player
// renderer handles dyes, mounts and accessories without changing the real pose.
public sealed class FolioShadows : ModPlayer
{
    public override void DrawPlayer(Camera camera)
    {
        if (Main.netMode == NetmodeID.Server || Player.dead || !Player.active ||
            Player.ownedProjectileCounts[ModContent.ProjectileType<FolioReplay>()] == 0) return;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Player.whoAmI || p.ModProjectile is not FolioReplay || p.ai[0] is <= 0 or > 7) continue;
            float turn = 1 - p.ai[0] / 7;
            Vector2 origin = p.Center - Player.Size * .5f;
            Main.PlayerRenderer.DrawPlayer(camera, Player, origin, Player.fullRotation, Player.fullRotationOrigin,
                .82f - .42f * turn);
        }
    }
}

public sealed class FolioReplay : ArsenalShot
{
    // 0: bookmark, positive: countdown with a locked heading, negative: released.
    public override void SetDefaults() => Setup(DamageClass.Melee, 58, 240);
    public override bool ShouldUpdatePosition() => Projectile.ai[0] < 0;
    public override bool? CanDamage() => Projectile.ai[0] < 0 ? null : false;

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers || !Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }
        if (Projectile.ai[0] < 0)
        {
            // A remote launch update can arrive before the local page turned.
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 20);
            return;
        }
        if (Projectile.ai[0] == 0) return;
        Projectile.timeLeft = Math.Max(Projectile.timeLeft, (int)Projectile.ai[0] + 1);
        if (--Projectile.ai[0] > 0) return;
        Projectile.ai[0] = -1;
        Projectile.timeLeft = 20;
        if (Mine) Projectile.netUpdate = true;
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -.28f + .13f * Projectile.ai[2], Volume = .48f },
                Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 at = Projectile.Center;
        float wait = Projectile.ai[0];
        float aim = Projectile.velocity.ToRotation();
        if (wait < 0)
        {
            float age = 20 - Projectile.timeLeft;
            Vector2 origin = at - Projectile.velocity * age;
            if (age < 7)
                Ring(origin, 32 + age * 15, PaperInk.Gold, .62f * (1 - age / 7),
                    .38f, aim + MathHelper.PiOver2);
            Streak(at - Projectile.velocity * 2, at, 36, PaperInk.Gold, .74f);
            return DrawCentered(Color.White, rotation: aim);
        }

        float turn = wait > 0 ? Math.Clamp(1 - wait / 8, 0, 1) : 0;
        float fade = wait > 0 ? 1 : Math.Min(1, Projectile.timeLeft / 25f);
        float leaf = Projectile.ai[1] + (Projectile.ai[2] - 2.5f) * .46f;
        float bearing = leaf + MathHelper.WrapAngle(aim - leaf) * turn;
        Vector2 dir = bearing.ToRotationVector2();
        Vector2 bookmark = at + dir * (32 + 4 * MathF.Sin(Main.GlobalTimeWrappedHourly * 5 + leaf));
        Streak(at, bookmark, 12, PaperInk.Teal, .5f * fade);
        if (wait > 0)
        {
            Streak(at - dir * 18, at + dir * (37 + 48 * turn), 21, PaperInk.Gold, .78f * turn);
            Star(bookmark, 18 + 42 * turn, PaperInk.Gold, .3f + .52f * turn, bearing);
        }
        PaperInk.Sprite(Projectile, bookmark, bearing, .48f + .52f * turn, (.56f + .44f * turn) * fade);
        return false;
    }
}

public sealed class PerspectiveLaw : ArsenalWeapon
{
    public override void SetDefaults() => Equip<VanishingArrow>(DamageClass.Ranged, 112, 24, 20, ammo: AmmoID.Arrow, rarity: ItemRarityID.Cyan);
    public override void AddRecipes() => Paper().Register();

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 dir = (Main.MouseWorld - pos).SafeNormalize(v.SafeNormalize(Vector2.UnitX));
        float distance = Math.Clamp(pos.Distance(Main.MouseWorld), 90, 850);
        Vector2 focus = pos + dir * distance;
        var volley = new VanishingArrow.Volley(dir);
        // All lanes take the same number of steps, even with a very near focus.
        float steps = Math.Max(1, MathF.Ceiling(distance / Math.Max(1, v.Length())));
        for (int i = -2; i <= 2; i++)
        {
            Vector2 origin = pos + new Vector2(-dir.Y, dir.X) * (i * 57);
            int slot = Projectile.NewProjectile(source, origin, (focus - origin) / steps, Item.shoot,
                damage, kb, player.whoAmI, focus.X, focus.Y, i);
            if ((uint)slot < Main.maxProjectiles && Main.projectile[slot].ModProjectile is VanishingArrow arrow)
                arrow.Group = volley;
        }
    }
}

public sealed class VanishingArrow : ArsenalShot
{
    // Owner-only quorum. Observers draw the actual child projectile, never a
    // predicted hit. A missing lane or another shooter's arrows cannot count.
    internal sealed class Volley(Vector2 heading)
    {
        internal readonly Vector2 Heading = heading;
        internal int Arrived;
    }
    internal Volley Group;
    private bool Collapse => Projectile.ai[2] == 3;
    private Vector2 Focus => new(Projectile.ai[0], Projectile.ai[1]);

    public override void SetDefaults() => Setup(DamageClass.Ranged, 16, 70, tiles: true);
    // The first hit belongs at the focus, before the piercing shaft moves away.
    public override bool ShouldUpdatePosition() => !Collapse || Projectile.timeLeft < 18;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Collapse && Projectile.timeLeft == 18)
            return PaperInk.Touches(targetHitbox, Focus, Focus, 60);
        return PaperInk.Touches(targetHitbox, Projectile.Center - Projectile.velocity,
            Projectile.Center, Projectile.width);
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Collapse)
        {
            if (Projectile.timeLeft > 18)
            {
                Projectile.timeLeft = 18;
                Projectile.Resize(42, 42);
                if (Main.netMode != NetmodeID.Server)
                    SoundEngine.PlaySound(SoundID.Item33 with { Volume = .65f, Pitch = -.4f }, Focus);
            }
            return;
        }
        if (!Mine || Group == null || !Projectile.WithinRange(Focus, 3)) return;
        Volley volley = Group;
        Group = null;
        if (++volley.Arrived != 3) return;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy() || npc.CountsAsACritter ||
                Vector2.DistanceSquared(Focus, Vector2.Clamp(Focus, npc.TopLeft, npc.BottomRight)) > 30 * 30) continue;
            Spawn<VanishingArrow>(Focus, volley.Heading * 33, 3, Focus.X, Focus.Y, 3);
            return;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 at = Projectile.Center;
        if (Collapse)
        {
            float flash = Math.Max(0, (Projectile.timeLeft - 10) / 8f);
            Ring(Focus, 75 + 68 * (1 - flash), PaperInk.Teal, flash * .84f, .55f, Projectile.rotation + MathHelper.PiOver2);
            Star(Focus, 136, PaperInk.Gold, flash * flash, Projectile.rotation);
            Streak(Focus, at, 36, PaperInk.Teal, .46f);
            Streak(Vector2.Lerp(Focus, at, Math.Max(0, 1 - 132 / Math.Max(1, at.Distance(Focus)))),
                at, 28, PaperInk.Gold, .88f);
            PaperInk.Sprite(Projectile, at, Projectile.rotation, 1.65f, 1);
            return false;
        }
        float remaining = Vector2.Dot(Focus - at, Projectile.velocity.SafeNormalize(Vector2.UnitX));
        if (remaining >= -4)
        {
            float near = 1 - Math.Min(1, Math.Abs(remaining) / 220);
            Streak(at, Focus, 9, PaperInk.Teal, .22f + .21f * near);
            Ring(Focus, 75 + 68 * (1 - near), PaperInk.Teal, .065f + .07f * near);
            Star(Focus, 26 + 42 * near, PaperInk.Gold, .05f + .12f * near);
        }
        return DrawCentered(Color.Lerp(lightColor, Color.White, .64f));
    }
}

public sealed class Redaction : ArsenalWeapon
{
    internal const int MaxPoints = 8;

    public override void SetDefaults() => Equip<EditPoint>(DamageClass.Magic, 350, 12, mana: 9, rarity: ItemRarityID.Cyan);
    public override void AddRecipes() => Paper().Register();

    internal static Vector2 Aim(Vector2 pos) =>
        pos + (Main.MouseWorld - pos).SafeNormalize(Vector2.UnitX) * Math.Min(670, pos.Distance(Main.MouseWorld));

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 point = Aim(pos);
        Span<int> slots = stackalloc int[MaxPoints];
        slots.Fill(-1);
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != Item.shoot) continue;
            int index = (int)Math.Abs(p.ai[2]) - 1;
            if ((uint)index >= MaxPoints) continue;
            slots[index] = p.whoAmI;
            count = Math.Max(count, index + 1);
        }
        Span<Vector2> path = stackalloc Vector2[MaxPoints];
        bool connected = count > 0;
        for (int i = 0; i < count; i++)
        {
            if (slots[i] < 0)
            {
                connected = false;
                continue;
            }
            path[i] = Main.projectile[slots[i]].Center;
        }
        connected = connected && Main.projectile[slots[count - 1]].timeLeft >= EditPoint.Lifetime - 36 &&
            Vector2.DistanceSquared(path[count - 1], point) <= 1400 * 1400;
        Vector2 previous = connected ? path[count - 1] : point;
        Vector2[] area = connected ? Enclose(path[..count], ref point) : null;
        bool tap = connected && Vector2.DistanceSquared(previous, point) < 16 * 16;
        if (!connected || area != null || count == MaxPoints && !tap)
        {
            for (int i = 0; i < count; i++)
            {
                if (slots[i] < 0) continue;
                Projectile old = Main.projectile[slots[i]];
                old.ai[2] = 0;
                old.netUpdate = true;
            }
            count = 0;
        }
        int nib = Projectile.NewProjectile(source, point, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI,
            previous.X, previous.Y, area != null || tap ? 0 : count + 1);
        if ((uint)nib < Main.maxProjectiles && !tap && count > 0 && nib != slots[count - 1])
        {
            Projectile prior = Main.projectile[slots[count - 1]];
            prior.ai[2] = -count;
            prior.netUpdate = true;
        }
        if (area == null) return;

        // Snapshot the closed contour. The old ink can now dry independently,
        // even if its slots are reused or its kill packets arrive first.
        int region = Projectile.NewProjectile(source, area[0], Vector2.Zero, ModContent.ProjectileType<EditRegion>(),
            (int)(damage * 1.5f), kb, player.whoAmI);
        if ((uint)region < Main.maxProjectiles && Main.projectile[region].ModProjectile is EditRegion tear)
        {
            tear.Vertices = area;
            tear.Projectile.netUpdate = true;
        }
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    // Close at an old nib or at the first crossing along this stroke. Keep only
    // the loop, excluding both the incoming and the overshooting end of the pen.
    private static Vector2[] Enclose(ReadOnlySpan<Vector2> path, ref Vector2 point)
    {
        if (path.Length < 3) return null;
        Vector2 from = path[^1], stroke = point - from;
        float nearest = 52 * 52, first = 1;
        int start = -1;
        Vector2 joint = default;
        for (int i = 0; i < path.Length - 2; i++)
        {
            float d = Vector2.DistanceSquared(point, path[i]);
            if (d > nearest) continue;
            nearest = d;
            start = i;
            joint = path[i];
        }
        bool snap = start >= 0;
        if (!snap)
        {
            for (int i = 0; i < path.Length - 2; i++)
            {
                Vector2 edge = path[i + 1] - path[i];
                float denom = Cross(stroke, edge);
                if (Math.Abs(denom) < 1) continue;
                float t = Cross(path[i] - from, edge) / denom;
                float u = Cross(path[i] - from, stroke) / denom;
                if (t <= 0 || t > first || u < 0 || u >= 1) continue;
                first = t;
                start = i;
                joint = from + t * stroke;
            }
        }
        if (start < 0) return null;
        float twiceArea = 0;
        for (int i = start + 1; i < path.Length - 1; i++)
            twiceArea += Cross(path[i] - joint, path[i + 1] - joint);
        if (Math.Abs(twiceArea) < 2400) return null;
        Vector2[] loop = path[start..].ToArray();
        loop[0] = joint;
        if (snap) point = joint;
        return loop;
    }
}

public sealed class EditPoint : ArsenalShot
{
    internal const int Lifetime = 300;
    // The signed ordinal in ai[2] is positive at the current nib, negative on
    // older points and zero once dry. Only the writer sees the preview.
    private Vector2 Start => new(Projectile.ai[0], Projectile.ai[1]);
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1500;
    public override void SetDefaults() => Setup(DamageClass.Magic, 18, Lifetime);
    public override bool? CanDamage() => Projectile.timeLeft >= Lifetime - 2 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        PaperInk.Touches(targetHitbox, Start, Projectile.Center, 30);

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers || !Owner.active || Owner.dead)
        {
            Projectile.Kill();
            return;
        }
        if (Mine && Projectile.ai[2] > 0 && Projectile.timeLeft < Lifetime - 36)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != Projectile.owner || p.type != Type || p.ai[2] == 0) continue;
                p.ai[2] = 0;
                p.netUpdate = true;
            }
        }
        if (Projectile.ai[2] == 0 && Projectile.timeLeft < Lifetime - 2)
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 9);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 end = Projectile.Center;
        float wet = Math.Max(0, (Projectile.timeLeft - Lifetime + 10) * .1f);
        float fade = Math.Min(1, Projectile.timeLeft / 12f);
        float angle = (end - Start).ToRotation();
        if (Mine && Projectile.ai[2] > 0 && Owner.HeldItem.ModItem is Redaction)
        {
            Vector2 nib = Redaction.Aim(Owner.MountedCenter);
            if (Vector2.DistanceSquared(end, nib) <= 1400 * 1400)
            {
                Streak(end, nib, 8, PaperInk.Red, .32f);
                Star(nib, 26, PaperInk.Red, .69f, (nib - end).ToRotation());
            }
        }
        PaperInk.Stroke(Start, end, fade * (.53f + .47f * wet), wet);
        if (wet > 0)
        {
            Vector2 flick = (angle - .56f).ToRotationVector2() * 19;
            Streak(end - flick, end + flick, 22, PaperInk.Red, wet);
            Star(end, 48, PaperInk.Gold, .58f * wet, angle);
        }
        Glow(end, 42, PaperInk.Red, .49f * fade);
        PaperInk.Sprite(Projectile, end, angle + wet * 1.8f, .77f + wet * .36f, fade);
        return false;
    }
}

public sealed class EditRegion : ArsenalShot
{
    internal Vector2[] Vertices;
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    public override void SetDefaults() => Setup(DamageClass.Magic, 18, 18);
    public override bool? CanDamage() => Mine && Vertices != null && Projectile.timeLeft == 18 ? null : false;

    public override void SendExtraAI(System.IO.BinaryWriter writer)
    {
        writer.Write((byte)(Vertices?.Length ?? 0));
        if (Vertices == null) return;
        foreach (Vector2 vertex in Vertices)
        {
            writer.Write(vertex.X);
            writer.Write(vertex.Y);
        }
    }

    public override void ReceiveExtraAI(System.IO.BinaryReader reader)
    {
        Vertices = null;
        int count = reader.ReadByte();
        if (count is < 3 or > Redaction.MaxPoints) return;
        Vector2[] loop = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 p = new(reader.ReadSingle(), reader.ReadSingle());
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) ||
                Vector2.DistanceSquared(p, Projectile.Center) > 12000 * 12000) return;
            loop[i] = p;
        }
        Vertices = loop;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Vertices == null) return false;
        Vector2 center = targetHitbox.Center.ToVector2();
        bool inside = false;
        Vector2 a = Vertices[^1];
        foreach (Vector2 b in Vertices)
        {
            if (PaperInk.Touches(targetHitbox, a, b, 18)) return true;
            if ((a.Y > center.Y) != (b.Y > center.Y) &&
                center.X < a.X + (center.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y))
                inside = !inside;
            a = b;
        }
        return inside;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server && Projectile.timeLeft == 18 && Vertices != null)
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = .72f, Pitch = -.26f }, Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Vertices == null) return false;
        float fade = Projectile.timeLeft / 18f;
        float t = 1 - fade * fade;
        Vector2 a = Vertices[^1];
        foreach (Vector2 b in Vertices)
        {
            Vector2 dir = (b - a).SafeNormalize(Vector2.UnitX);
            Vector2 normal = new(-dir.Y, dir.X);
            PaperInk.Stroke(a, b, fade, fade);
            Vector2 split = Vector2.Lerp(a, b, t);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 lift = normal * (side * 14 * t);
                Streak(a + lift, split, 12, PaperInk.Gold, .7f * fade);
                Vector2 scrap = split + lift - dir * (12 * t);
                PaperInk.Sprite(Projectile, scrap, dir.ToRotation() + side * t * 3, .74f, .76f * fade);
            }
            Star(b, 62, PaperInk.Gold, .84f * fade * fade, dir.ToRotation());
            a = b;
        }
        return false;
    }
}

internal static class PaperInk
{
    internal static readonly Color Teal = new(75, 201, 224);
    internal static readonly Color Gold = new(255, 190, 98);
    internal static readonly Color Red = new(255, 46, 62);

    internal static bool Touches(Rectangle target, Vector2 a, Vector2 b, float width)
    {
        if (Vector2.DistanceSquared(b, Vector2.Clamp(b, target.TopLeft(), target.BottomRight())) <= width * width * .25f)
            return true;
        float distance = 0;
        return a != b && Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), a, b, width, ref distance);
    }

    internal static void Stroke(Vector2 a, Vector2 b, float ink, float wet)
    {
        Beam(a, b, 11 + 16 * wet, Red, .83f * ink);
        Streak(a, b, 12, Red, .85f * ink);
        Streak(Vector2.Lerp(a, b, .32f), b, 7, Gold, .53f * ink * wet);
    }

    internal static void Sprite(Projectile p, Vector2 at, float angle, float scale, float fade)
    {
        var texture = Terraria.GameContent.TextureAssets.Projectile[p.type].Value;
        Main.EntitySpriteDraw(texture, at - Main.screenPosition, null, Color.White * fade, angle,
            texture.Size() * .5f, scale, Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
    }
}
