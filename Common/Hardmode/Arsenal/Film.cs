using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class Silhouette : ArsenalWeapon
{
    public override void SetDefaults() => Equip<FilmCut>(DamageClass.Melee, 117, 20);
    public override void AddRecipes() => CreateRecipe().AddIngredient<FilmScrap>(6).AddTile(TileID.MythrilAnvil).Register();
}

public sealed class FilmCut : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 42, 30);

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Projectile.numHits > 0 || !target.CanBeChasedBy()) return;
        int type = ModContent.ProjectileType<FilmShadow>();
        Projectile prior = ArsenalWeapon.Find(Projectile.owner, type);
        if (prior != null && prior.ai[0] == target.whoAmI) return;
        prior?.Kill();
        Vector2 pos = Owner.Center + (target.Center - Owner.Center).SafeNormalize(Vector2.UnitX) * 124;
        Spawn<FilmShadow>(pos, Vector2.Zero, 1, target.whoAmI, target.type, Projectile.identity);
    }

    public override void AI()
    {
        Projectile.rotation += .36f;
        if (!Mine || Projectile.ai[0] != 0) return;
        Projectile shadow = ArsenalWeapon.Find(Projectile.owner, ModContent.ProjectileType<FilmShadow>());
        if (shadow == null || shadow.ai[2] == Projectile.identity || !Projectile.Hitbox.Intersects(shadow.Hitbox)) return;
        NPC target = Target((int)shadow.ai[0]);
        if (target == null || target.type != shadow.ai[1] || !target.WithinRange(Owner.Center, 1100)) return;
        Projectile.ai[0] = 1;
        Projectile.netUpdate = true;
        Spawn<ShadowWound>(target.Center, Vector2.Zero, 1.45f, target.whoAmI, target.type);
    }
}

public sealed class FilmShadow : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 74, 240);
    public override bool? CanDamage() => false;
    public override void AI()
    {
        NPC target = Target((int)Projectile.ai[0]);
        if (Mine && (target == null || target.type != Projectile.ai[1] || Owner.dead ||
            !Owner.WithinRange(target.Center, 1100))) Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 center = Projectile.Center;
        int age = 240 - Projectile.timeLeft;
        float exposure = Math.Max(0, 1 - age / 14f);
        float fade = Math.Min(1, Projectile.timeLeft / 16f);
        WeaponLight.Glow(center, 104, PaperInk.Teal, (.15f + .33f * exposure) * fade);
        if (Target((int)Projectile.ai[0]) is NPC target && target.type == Projectile.ai[1] &&
            target.frame.Width > 0 && target.frame.Height > 0 &&
            Terraria.GameContent.TextureAssets.Npc[target.type]?.Value is { } texture && texture.Bounds.Contains(target.frame))
        {
            float scale = Math.Min(60f / target.frame.Width, 44f / target.frame.Height);
            Vector2 origin = target.frame.Size() / 2;
            // Two exposures register into a single dark image as the film develops.
            Main.EntitySpriteDraw(texture, center + Vector2.UnitX * (2 + exposure * 7) - Main.screenPosition,
                target.frame, new Color(99, 205, 241, 0) * ((.35f + .4f * exposure) * fade), 0, origin, scale, 0);
            Color shadow = Color.Lerp(new Color(55, 34, 80), new Color(255, 220, 154), exposure);
            Main.EntitySpriteDraw(texture, center - Main.screenPosition, target.frame, shadow * (.9f * fade),
                0, origin, scale, 0);
        }
        if (exposure > 0)
        {
            Vector2 scan = center + Vector2.UnitY * (22 - 44 * exposure);
            WeaponLight.Beam(scan - Vector2.UnitX * 32, scan + Vector2.UnitX * 32, 9, PaperInk.Gold, .72f);
        }
        return DrawCentered(Color.White * fade, fitWidth: true);
    }
}

public sealed class ShadowWound : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 42, 3);
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 cut = new(37, -28);
        WeaponLight.Streak(Projectile.Center - cut, Projectile.Center + cut, 18, PaperInk.Gold, .72f);
        return DrawCentered(Color.White);
    }

    public override bool? CanHitNPC(NPC target) =>
        target.whoAmI == Projectile.ai[0] && target.type == Projectile.ai[1] ? null : false;
}

public sealed class RunawayProjector : ArsenalWeapon
{
    public override void SetDefaults()
    {
        Equip<FilmProjector>(DamageClass.Summon, 84, 27, mana: 12);
        Item.sentry = true;
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient<FilmScrap>(6).AddTile(TileID.MythrilAnvil).Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 point = pos + v.SafeNormalize(Vector2.UnitX) * Math.Min(650, pos.Distance(Main.MouseWorld));
        Projectile.NewProjectile(source, point, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI);
        player.UpdateMaxTurrets();
    }
}

public sealed class FilmProjector : ArsenalShot
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        NPC target = Target((int)Projectile.ai[1] - 1);
        if (target == null) return DrawSideView(lightColor, 1);
        Vector2 aim = target.Center - Projectile.Center;
        DrawSideView(lightColor, aim.X);
        int tick = (int)Projectile.ai[0] % 60 - 1;
        if (tick is >= 0 and < 18)
        {
            float flash = 1 - tick % 6 / 6f;
            Vector2 lens = Projectile.Center + new Vector2(aim.X < 0 ? -16 : 16, -3);
            WeaponLight.Streak(lens + aim.SafeNormalize(Vector2.UnitX) * 66, lens, 22, PaperInk.Gold, .38f * flash);
            WeaponLight.Star(lens, 42, PaperInk.Gold, .72f * flash, aim.ToRotation());
        }
        return false;
    }

    public override void SetDefaults()
    {
        Setup(DamageClass.Summon, 34, Projectile.SentryLifeTime);
        Projectile.sentry = Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override void AI()
    {
        int tick = (int)(Projectile.ai[0]++ % 60);
        if (!Mine) return;
        if (tick == 0)
        {
            NPC target = ArsenalWeapon.Nearest(Projectile.Center, 700);
            Projectile.ai[1] = target == null ? 0 : target.whoAmI + 1;
            Projectile.netUpdate = true;
        }
        if (tick is 0 or 6 or 12 && Target((int)Projectile.ai[1] - 1) is NPC actor)
        {
            Vector2 v = (actor.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 17;
            Spawn<FilmFrame>(Projectile.Center, v);
        }
    }
}

public sealed class FilmFrame : ArsenalShot
{
    public override void SetStaticDefaults() => ProjectileID.Sets.SentryShot[Type] = true;
    public override void SetDefaults() => Setup(DamageClass.Summon, 24, 94);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        int back = 47 - Projectile.timeLeft;
        if (back is >= -5 and <= 8)
        {
            // The first reverse step draws at timeLeft 46. Keep the shutter fixed at the turn.
            Vector2 turn = Projectile.Center - Projectile.velocity * back;
            float flash = 1 - Math.Abs(back) / (back < 0 ? 6f : 9f);
            Vector2 axis = Projectile.velocity.SafeNormalize(Vector2.UnitX) * (back > 0 ? -1 : 1);
            Vector2 edge = axis * Math.Abs(back) * 4;
            Vector2 half = new Vector2(-axis.Y, axis.X) * 24;
            WeaponLight.Beam(turn - edge - half, turn - edge + half, 9, PaperInk.Teal, .56f * flash);
            WeaponLight.Beam(turn + edge - half, turn + edge + half, 9, PaperInk.Gold, .56f * flash);
        }
        return DrawCentered(back > 0 ? new Color(142, 234, 255) : new Color(255, 220, 162));
    }

    public override void AI()
    {
        if (Projectile.timeLeft == 47)
        {
            Array.Clear(Projectile.localNPCImmunity);
            Projectile.velocity *= -1;
            Projectile.netUpdate = Mine;
        }
        Face(DustID.Shadowflame);
    }
}
