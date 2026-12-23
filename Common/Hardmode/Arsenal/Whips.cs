using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public abstract class ArsenalWhip : ArsenalWeapon
{
    public override bool MeleePrefix() => true;
    protected void ConfigureWhip<T>(int damage, int rarity) where T : ModProjectile
    {
        Item.DefaultToWhip(ModContent.ProjectileType<T>(), damage, 3, 6, 28);
        Item.width = Item.height = 44;
        Item.rare = rarity;
        Item.value = Item.sellPrice(gold: 5);
    }
}

public sealed class PaperDragonslayer : ArsenalWhip
{
    public override void SetDefaults() => ConfigureWhip<DragonWhip>(146, ItemRarityID.Cyan);
    public override void AddRecipes() => Paper().Register();
}

public sealed class LanternParade : ArsenalWhip
{
    public override void SetDefaults() => ConfigureWhip<LanternWhip>(113, ItemRarityID.Yellow);
    public override void AddRecipes() => CreateRecipe().AddIngredient<HarvestWax>(6).AddTile(TileID.MythrilAnvil).Register();
}

public abstract class WhipStrike : ArsenalShot
{
    // Shared draw scratch only. Leave the engine's collision points untouched.
    private static readonly List<Vector2> DrawPoints = new(32);

    public override void SetStaticDefaults() => ProjectileID.Sets.IsAWhip[Type] = true;
    public override void SetDefaults() => Projectile.DefaultToWhip();

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var points = DrawPoints;
        points.Clear();
        Projectile.FillWhipControlPoints(Projectile, points);
        Projectile.GetWhipSettings(Projectile, out float duration, out _, out _);
        float t = Projectile.ai[0] / Math.Max(duration, 1);
        // Run out to the tip at full extension and roll back with the retracting whip.
        float wave = Math.Clamp(t < .65f ? t / .65f : (1 - t) / .35f, 0, 1);
        float crest = wave * (points.Count - 1);
        Color accent = this is DragonWhip ? PaperInk.Teal : PaperInk.Gold;
        var texture = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
        float rim = texture.Width * .46f * (this is DragonWhip ? 1 : -1);
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 diff = points[i] - points[i - 1];
            float strength = Math.Max(0, 1 - Math.Abs(crest - i) / 4) * Math.Min(wave * 2, 1);
            var scale = new Vector2(1f, (diff.Length() + 2) / texture.Height);
            Main.EntitySpriteDraw(texture, points[i - 1] - Main.screenPosition, null,
                Color.White, diff.ToRotation() - MathHelper.PiOver2,
                new Vector2(texture.Width / 2, 0), scale, 0);
            if (strength <= 0) continue;
            Vector2 offset = new Vector2(-diff.Y, diff.X).SafeNormalize(Vector2.Zero) * rim;
            WeaponLight.Beam(points[i - 1] + offset, points[i] + offset, 15, accent, .58f * strength);
            if (crest > i - 1 && crest <= i)
            {
                Vector2 spark = points[i - 1] + offset + diff * (crest - i + 1);
                WeaponLight.Star(spark, 14 + 26 * wave, accent, .8f * wave, diff.ToRotation());
            }
        }
        points.Clear();
        return false;
    }

    public sealed override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine) return;
        Owner.MinionAttackTargetNPC = target.whoAmI;
        Tag(target);
        Projectile.damage = (int)(Projectile.damage * .75f);
    }
    protected abstract void Tag(NPC target);
}

public sealed class DragonWhip : WhipStrike
{
    protected override void Tag(NPC target)
    {
        if (Projectile.numHits > 0) return;
        for (int i = -1; i <= 1; i += 2)
            Spawn<PaperDragon>(target.Center + new Vector2(i * 175, -75), Vector2.Zero, .85f, target.whoAmI, i);
    }
}

public sealed class PaperDragon : ArsenalShot
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 heading = Projectile.velocity;
        if (Projectile.timeLeft >= 24 && Target((int)Projectile.ai[0]) is NPC target)
        {
            heading = target.Center - Projectile.Center;
            float fold = (Projectile.timeLeft - 24) / 8f;
            Vector2 axis = heading.SafeNormalize(Vector2.UnitX);
            Vector2 wing = new Vector2(-axis.Y, axis.X) * (10 + 32 * fold);
            Vector2 nose = Projectile.Center + axis * 20;
            Vector2 tail = Projectile.Center - axis * 34;
            WeaponLight.Streak(tail - wing, nose, 12, PaperInk.Teal, .45f);
            WeaponLight.Streak(tail + wing, nose, 12, PaperInk.Teal, .45f);
            WeaponLight.Star(nose, 40, PaperInk.Gold, .8f * (1 - fold), heading.ToRotation());
        }
        return DrawFlying(lightColor, heading);
    }

    public override void SetDefaults() => Setup(DamageClass.Summon, 40, 32);
    public override void AI()
    {
        if (Projectile.timeLeft >= 24 && Target((int)Projectile.ai[0]) is NPC target)
        {
            Projectile.Center = target.Center + new Vector2(Projectile.ai[1] * 175, -75);
            if (Projectile.timeLeft == 24) Projectile.velocity = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 22;
        }
        Face(DustID.Silver);
    }
    public override bool? CanDamage() => Projectile.timeLeft >= 24 ? false : null;
}

public sealed class LanternWhip : WhipStrike
{
    protected override void Tag(NPC target)
    {
        int type = ModContent.ProjectileType<ParadeLight>();
        ArsenalWeapon.Find(Projectile.owner, type, target.whoAmI)?.Kill();
        Spawn<ParadeLight>(target.Top, Vector2.Zero, .65f, target.whoAmI, target.type);
    }
}

public sealed class ParadeLight : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Summon, 28, 240);
    public override bool? CanDamage() => false;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 wick = Projectile.Center - Vector2.UnitY * 2;
        float heat = Projectile.ai[2] / 20f;
        float flicker = .5f + .5f * MathF.Sin(Projectile.timeLeft * .41f);
        WeaponLight.Glow(wick, 34 + 48 * heat + 6 * flicker, PaperInk.Gold, .14f + .48f * heat);
        DrawCentered(Color.Lerp(lightColor, Color.White, .45f + .55f * heat));
        if (heat > 0)
        {
            WeaponLight.Star(wick, 26 + 15 * heat, PaperInk.Gold, .85f * heat);
            Vector2 ember = wick + new Vector2(7 * flicker - 4, -38 * (1 - heat));
            WeaponLight.Streak(ember + Vector2.UnitY * 14, ember, 7, PaperInk.Gold, .7f * heat);
        }
        return false;
    }

    public override void AI()
    {
        if (Target((int)Projectile.ai[0]) is not NPC target || target.type != (int)Projectile.ai[1])
        {
            if (Mine) Projectile.Kill();
            return;
        }
        Projectile.Center = target.Top - Vector2.UnitY * 24;
        if (Projectile.ai[2] > 0) Projectile.ai[2]--;
        Projectile.alpha = Projectile.ai[2] > 0 ? 0 : 110;
    }

    public void Ignite(NPC target)
    {
        if (!Mine || Projectile.ai[2] != 0 || Projectile.ai[1] != target.type) return;
        Projectile.ai[2] = 20;
        Projectile.netUpdate = true;
        Spawn<LanternFlame>(target.Center, Vector2.Zero);
    }
}

public sealed class LanternFlame : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Summon, 114, 6);
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        float heat = Projectile.timeLeft / 6f;
        WeaponLight.Ring(Projectile.Center, 134 - 86 * heat, PaperInk.Gold, .65f * heat);
        return DrawCentered(Color.White * (.3f + .48f * heat), fitWidth: true);
    }
}

// Input-only hooks. All timers and target IDs live on their owner's projectiles.
public sealed class ArsenalPlayer : ModPlayer
{
    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (Player.whoAmI != Main.myPlayer || info.PvP ||
            info.DamageSource.SourceNPCIndex < 0 && info.DamageSource.SourceProjectileLocalIndex < 0)
            return false;
        return ArsenalWeapon.Find(Player.whoAmI, ModContent.ProjectileType<TideGuard>())?.ModProjectile is TideGuard guard
            && guard.Block();
    }

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Player.whoAmI != Main.myPlayer || proj.owner != Player.whoAmI || damageDone <= 0 ||
            !proj.minion && !ProjectileID.Sets.MinionShot[proj.type] || proj.ModProjectile is LanternFlame) return;
        int type = ModContent.ProjectileType<ParadeLight>();
        if (Player.ownedProjectileCounts[type] > 0 &&
            ArsenalWeapon.Find(Player.whoAmI, type, target.whoAmI)?.ModProjectile is ParadeLight lamp)
            lamp.Ignite(target);
    }
}
