using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class ThousandFolio : ArsenalWeapon
{
    public override void SetDefaults() => Equip<FolioCut>(DamageClass.Melee, 142, 15, rarity: ItemRarityID.Cyan);
    public override void AddRecipes()
    {
        Paper().AddIngredient<UniversalRoar>().Register();
        Paper().AddIngredient<LooseCover>().Register();
    }

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Projectile.NewProjectile(source, pos, v, Item.shoot, damage, kb, player.whoAmI, v.ToRotation());
        // Rank only surviving cuts. Expired cuts can leave gaps and reused projectile slots.
        Span<int> cuts = stackalloc int[6];
        int count = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != Item.shoot || p.ai[1] != 0) continue;
            int index = count++;
            while (index > 0 && Main.projectile[cuts[index - 1]].timeLeft > p.timeLeft)
            {
                cuts[index] = cuts[index - 1];
                index--;
            }
            cuts[index] = p.whoAmI;
            if (count == cuts.Length) break;
        }
        if (count < cuts.Length) return;
        for (int i = 0; i < count; i++)
        {
            Projectile p = Main.projectile[cuts[i]];
            p.ai[1] = 26 + 4 * i;
            p.netUpdate = true;
        }
    }
}

public sealed class FolioCut : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 42, 240);
    public override bool? CanDamage() => Projectile.velocity == Vector2.Zero ? false : null;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Projectile.velocity != Vector2.Zero)
            return DrawCentered(lightColor);

        // A resting page preserves the direction of the stroke. The gold tip rewinds first.
        Vector2 center = Projectile.Center;
        Vector2 direction = Projectile.ai[0].ToRotationVector2();
        Vector2 normal = new(-direction.Y, direction.X);
        float wait = Projectile.ai[1];
        float fade = wait > 0 ? 1 : Math.Min(1, Projectile.timeLeft / 25f);
        float wet = Math.Clamp((Projectile.timeLeft - 205) / 14f, 0, 1);
        Vector2 end = center + direction * (25 + 9 * wet);
        Vector2 start = center - direction * 38;
        WeaponLight.Streak(start, end, 17, PaperInk.Teal, (.22f + wet * .4f) * fade);
        WeaponLight.Streak(start + normal * 6, center - normal * 3, 7, PaperInk.Teal, .26f * fade);
        DrawCentered(Color.Lerp(lightColor, Color.White, .5f) * (.64f * fade), rotation: Projectile.ai[0]);
        if (wait > 0)
        {
            float rewind = .3f * Math.Max(0, 1 - wait / 46f) + .7f * Math.Max(0, 1 - wait / 12f);
            Vector2 pen = Vector2.Lerp(end, start, rewind);
            WeaponLight.Streak(end, pen, 12, PaperInk.Gold, .65f * rewind);
            WeaponLight.Star(pen, 12 + 30 * rewind, PaperInk.Gold, .17f + .7f * rewind, Projectile.ai[0]);
        }
        return false;
    }

    public override void AI()
    {
        if (Projectile.timeLeft <= 220) Projectile.velocity = Vector2.Zero;
        if (Projectile.ai[1] > 0)
        {
            // A cut committed just before the four-second deadline must survive until its turn.
            Projectile.timeLeft = Math.Max(Projectile.timeLeft, (int)Projectile.ai[1] + 1);
            if (--Projectile.ai[1] == 0)
            {
                Spawn<FolioReplay>(Projectile.Center, Projectile.ai[0].ToRotationVector2() * -23, 1.65f);
                Projectile.Kill();
                return;
            }
        }
        Projectile.rotation += .24f;
        Projectile.scale = Projectile.velocity == Vector2.Zero ? .65f : 1.25f;
    }
}

public sealed class FolioReplay : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 58, 18);
    public override void AI() => Face(DustID.Silver);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        int age = 18 - Projectile.timeLeft;
        if (age < 7)
        {
            Vector2 origin = Projectile.Center - Projectile.velocity * age;
            WeaponLight.Ring(origin, 26 + age * 13, PaperInk.Gold, .48f * (1 - age / 7f),
                .35f, Projectile.rotation + MathHelper.PiOver2);
        }
        return DrawCentered(Color.Lerp(lightColor, Color.White, .65f));
    }
}

public sealed class PerspectiveLaw : ArsenalWeapon
{
    public override void SetDefaults() => Equip<VanishingArrow>(DamageClass.Ranged, 69, 24, 20, ammo: AmmoID.Arrow, rarity: ItemRarityID.Cyan);
    public override void AddRecipes() => Paper().Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 dir = v.SafeNormalize(Vector2.UnitX);
        Vector2 focus = pos + dir * Math.Clamp(pos.Distance(Main.MouseWorld), 90, 850);
        for (int i = -2; i <= 2; i++)
        {
            Vector2 origin = pos + dir.RotatedBy(MathHelper.PiOver2) * (i * 57);
            Projectile.NewProjectile(source, origin, (focus - origin).SafeNormalize(Vector2.UnitX) * v.Length(), Item.shoot,
                damage, kb, player.whoAmI, focus.X, focus.Y);
        }
    }
}

public sealed class VanishingArrow : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Ranged, 16, 70, tiles: true);
    public override void AI() => Face(DustID.Silver);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 focus = new(Projectile.ai[0], Projectile.ai[1]);
        float remaining = Vector2.Dot(focus - Projectile.Center, Projectile.velocity.SafeNormalize(Vector2.UnitX));
        // Five faint contributions converge into one flash. No leader arrow is required.
        if (remaining is > -118 and < 340)
        {
            float near = 1 - Math.Min(1, Math.Abs(remaining) / 118);
            if (remaining > 68)
            {
                float approach = (340 - remaining) / 272;
                WeaponLight.Streak(Projectile.Center, focus, 7, PaperInk.Teal, .15f * approach);
            }
            else
            {
                WeaponLight.Ring(focus, 25 + Math.Abs(remaining), PaperInk.Teal, .095f * near);
                WeaponLight.Star(focus, 65, PaperInk.Gold, .19f * near * near);
            }
        }
        return DrawCentered(Projectile.WithinRange(focus, 68) ? Color.White : lightColor);
    }
    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Projectile.WithinRange(new Vector2(Projectile.ai[0], Projectile.ai[1]), 68))
            modifiers.SourceDamage *= 1.6f;
    }
}

public sealed class Redaction : ArsenalWeapon
{
    public override void SetDefaults() => Equip<EditPoint>(DamageClass.Magic, 162, 12, mana: 9, rarity: ItemRarityID.Cyan);
    public override void AddRecipes() => Paper().Register();

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 point = pos + v.SafeNormalize(Vector2.UnitX) * Math.Min(670, pos.Distance(Main.MouseWorld));
        Projectile start = Find(player.whoAmI, Item.shoot, 0);
        Projectile middle = Find(player.whoAmI, Item.shoot, 1);
        if (start == null)
        {
            middle?.Kill();
            Projectile.NewProjectile(source, point, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI);
        }
        else if (middle == null)
            Projectile.NewProjectile(source, point, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI, 1);
        else
        {
            Projectile.NewProjectile(source, point, Vector2.Zero, ModContent.ProjectileType<EditRegion>(),
                damage, kb, player.whoAmI, start.identity, middle.identity);
            start.timeLeft = middle.timeLeft = 28;
            start.ai[0] = middle.ai[0] = 2;
            start.netUpdate = middle.netUpdate = true;
        }
    }
}

public sealed class EditPoint : ArsenalShot
{
    private Projectile strokeStart;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1500;
    public override void SetDefaults() => Setup(DamageClass.Magic, 16, 240);
    public override bool? CanDamage() => false;
    public override void AI()
    {
        if (Projectile.ai[0] == 2) Projectile.timeLeft = Math.Min(Projectile.timeLeft, 28);
        if (Main.netMode != NetmodeID.Server && Projectile.ai[0] == 1)
            strokeStart ??= ArsenalWeapon.Find(Projectile.owner, Type, 0);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Projectile.ai[0] == 1 && strokeStart is { active: true } && strokeStart.owner == Projectile.owner &&
            strokeStart.type == Type && strokeStart.ai[0] == 0)
        {
            float t = (240 - Projectile.timeLeft) % 36 / 36f;
            PaperInk.Stroke(strokeStart.Center, Projectile.Center, t, .25f);
        }
        if (Projectile.ai[0] != 2)
            WeaponLight.Glow(Projectile.Center, 46, PaperInk.Teal, .38f);
        return DrawCentered(Color.White);
    }
}

public sealed class EditRegion : ArsenalShot
{
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1500;
    public override void SetDefaults() => Setup(DamageClass.Magic, 18, 24, 8);
    private Projectile first, second;

    private Projectile Point(float identity)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Projectile.owner && p.identity == identity && p.ModProjectile is EditPoint)
                return p;
        return null;
    }

    private static float Side(Vector2 a, Vector2 b, Vector2 x) =>
        (b.X - a.X) * (x.Y - a.Y) - (b.Y - a.Y) * (x.X - a.X);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (first == null || second == null)
            return false;
        Vector2 a = first.Center, b = second.Center, c = Projectile.Center, p = targetHitbox.Center.ToVector2();
        float x = Side(a, b, p), y = Side(b, c, p), z = Side(c, a, p);
        if (x > 0 && y > 0 && z > 0 || x < 0 && y < 0 && z < 0) return true;
        float distance = 0;
        return Touches(a, b) || Touches(b, c) || Touches(c, a);
        bool Touches(Vector2 from, Vector2 to) => targetHitbox.Contains(from.ToPoint()) ||
            from != to && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), from, to, 18, ref distance);
    }

    public override void AI()
    {
        first = Point(Projectile.ai[0]);
        second = Point(Projectile.ai[1]);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (first is { active: true } && second is { active: true })
        {
            // The first visible tick follows the first damage step. Sweep from a new vertex on each hit.
            int age = Math.Max(0, 23 - Projectile.timeLeft);
            float t = age % 8 / 8f;
            Vector2 a = first.Center, b = second.Center, c = Projectile.Center;
            if (age >= 16) (a, b, c) = (c, a, b);
            else if (age >= 8) (a, b, c) = (b, c, a);
            float pulse = (1 - t) * (1 - t);
            PaperInk.Stroke(a, b, t, pulse);
            PaperInk.Stroke(b, c, t, pulse);
            PaperInk.Stroke(c, a, t, pulse);
            WeaponLight.Star(a, 58, PaperInk.Gold, .75f * pulse);
            WeaponLight.Beam(Vector2.Lerp(a, b, t), Vector2.Lerp(a, c, t), 16, PaperInk.Gold, .36f * (1 - t));
        }
        return DrawCentered(Color.White);
    }
}

internal static class PaperInk
{
    internal static readonly Color Teal = new(75, 201, 224);
    internal static readonly Color Gold = new(255, 190, 98);

    internal static void Stroke(Vector2 a, Vector2 b, float t, float pulse)
    {
        WeaponLight.Beam(a, b, 10 + 8 * pulse, Teal, .42f + .25f * pulse);
        Vector2 pen = Vector2.Lerp(a, b, t);
        WeaponLight.Streak(Vector2.Lerp(a, b, Math.Max(0, t - .33f)), pen, 10, Gold, .48f);
        WeaponLight.Glow(pen, 24, Gold, .32f);
    }
}
