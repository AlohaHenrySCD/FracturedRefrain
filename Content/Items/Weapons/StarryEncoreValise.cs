using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

/// <summary>
/// Endgame magic briefcase deeply linked with Niar Fer's Grand Encore:
/// Left click rapidly fires wall-piercing homing star streams with multi-hit true-damage splash and auto-summons Kaltons.
/// Right click unleashes Grand Encore: opens <see cref="PlayerStarryDomain"/>, triggers full-durability waltz blasts on all Kaltons,
/// and fills the field to 8 Kaltons.
/// </summary>
public class StarryEncoreValise : ModItem
{
    protected virtual int EncoreCooldownTicks => 1200;
    protected virtual int AutoKaltonCooldownTicks => 18;
    protected virtual int MaxKaltonsNormal => 5;
    protected virtual int MaxKaltonsEncore => 8;
    protected virtual float AimRange => 1800f;
    protected virtual float CursorRange => float.PositiveInfinity;
    protected virtual StarryEncorePlayer State(Player player) => player.GetModPlayer<StarryEncorePlayer>();
    protected virtual Vector2 KaltonLeap(int count) => new(Main.rand.NextFloat(-6.5f, 6.5f), -6.5f);

    public override void SetDefaults()
    {
        Item.width = 56;
        Item.height = 46;
        Item.DamageType = DamageClass.Magic;
        Item.damage = 960;
        Item.crit = 24;
        Item.useTime = 14;
        Item.useAnimation = 14;
        Item.mana = 0;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noMelee = true;
        Item.autoReuse = true;
        Item.knockBack = 2.5f;
        Item.shootSpeed = 18f;
        Item.rare = ItemRarityID.Purple;
        Item.value = Item.sellPrice(platinum: 2);
        Item.shoot = ModContent.ProjectileType<PlayerStarryStream>();
        Item.UseSound = SoundID.Item117 with { Volume = 0.55f, Pitch = -0.15f, PitchVariance = 0.2f };
    }

    public override Vector2? HoldoutOffset() => new Vector2(-4f, 4f);

    public override bool AltFunctionUse(Player player) => true;

    public override void ModifyManaCost(Player player, ref float reduce, ref float mult)
    {
        if (player.altFunctionUse == 2)
        {
            mult = 0f;
        }
    }

    public override bool CanUseItem(Player player)
    {
        StarryEncorePlayer modPlayer = State(player);
        if (player.altFunctionUse == 2)
        {
            if (modPlayer.EncoreCooldown > 0)
            {
                return false;
            }

            Item.mana = 0;
            Item.useTime = 18;
            Item.useAnimation = 18;
            Item.UseSound = null;
            return true;
        }

        Item.mana = 0;
        Item.useTime = 14;
        Item.useAnimation = 14;
        Item.UseSound = SoundID.Item117 with { Volume = 0.55f, Pitch = -0.15f, PitchVariance = 0.2f };
        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (Main.myPlayer != player.whoAmI)
        {
            return false;
        }

        StarryEncorePlayer modPlayer = State(player);
        if (player.altFunctionUse == 2)
        {
            TriggerGrandEncore(player, modPlayer, source, damage, knockback);
            return false;
        }

        FireLeftClickStreams(player, modPlayer, source, velocity, damage, knockback);
        return false;
    }

    private void TriggerGrandEncore(
        Player player,
        StarryEncorePlayer modPlayer,
        EntitySource_ItemUse_WithAmmo source,
        int damage,
        float knockback)
    {
        modPlayer.EncoreCooldown = EncoreCooldownTicks;
        modPlayer.KaltonSustainTimer = 300;

        int encoreDamage = Math.Max(1, (int)MathF.Round(damage * modPlayer.EncoreMultiplier));
        int domainType = modPlayer.DomainType;
        int kaltonType = modPlayer.KaltonType;
        int blastType = modPlayer.BlastType;

        int existingKaltons = 0;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.owner != player.whoAmI)
            {
                continue;
            }

            if (proj.type == domainType)
            {
                proj.Kill();
            }
            else if (proj.type == kaltonType)
            {
                existingKaltons++;
                Projectile.NewProjectile(
                    source,
                    proj.Center,
                    Vector2.Zero,
                    blastType,
                    encoreDamage,
                    6.5f,
                    player.whoAmI,
                    ai0: PlayerStarryBlast.DefaultRadius);

                proj.ai[1] = modPlayer.Durability;
                proj.ai[2] = 24f;
                proj.timeLeft = 1800;
                proj.netUpdate = true;
            }
        }

        Projectile.NewProjectile(
            source,
            player.Center,
            Vector2.Zero,
            domainType,
            encoreDamage,
            knockback,
            player.whoAmI);

        int needed = Math.Max(0, MaxKaltonsEncore - existingKaltons);
        for (int i = 0; i < needed; i++)
        {
            float angle = MathHelper.TwoPi * i / Math.Max(1, needed) - MathHelper.PiOver2;
            Vector2 leapVel = angle.ToRotationVector2() * 11f;
            Projectile.NewProjectile(
                source,
                player.Center + leapVel * 1.5f,
                leapVel,
                kaltonType,
                damage,
                4.5f,
                player.whoAmI,
                ai0: 0f,
                ai1: modPlayer.Durability,
                ai2: 18f);
        }

        if (Main.netMode != NetmodeID.Server)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.72f, Pitch = -0.1f }, player.Center);
            SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.55f, Pitch = 0.15f }, player.Center);

            const int burstCount = 28;
            for (int i = 0; i < burstCount; i++)
            {
                float a = MathHelper.TwoPi * i / burstCount;
                Vector2 dir = a.ToRotationVector2();
                int dustType = i % 2 == 0 ? DustID.Enchanted_Gold : DustID.DungeonSpirit;
                Dust d = Dust.NewDustPerfect(
                    player.Center + dir * 18f,
                    dustType,
                    dir * Main.rand.NextFloat(3.8f, 7.2f),
                    70,
                    default,
                    Main.rand.NextFloat(1.05f, 1.48f));
                d.noGravity = true;
            }
        }
    }

    private void FireLeftClickStreams(
        Player player,
        StarryEncorePlayer modPlayer,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 velocity,
        int damage,
        float knockback)
    {
        bool encore = modPlayer.HasActiveDomain();
        int shotDamage = encore ? Math.Max(1, (int)MathF.Round(damage * modPlayer.EncoreMultiplier)) : damage;
        int streamCount = encore ? 3 : 2;
        int streamType = Item.shoot;

        List<NPC> targets = FindNearestTargetsToCursor(player, Main.MouseWorld, streamCount);
        Vector2 baseDir = velocity.SafeNormalize(Vector2.UnitX * player.direction);

        for (int i = 0; i < streamCount; i++)
        {
            NPC target = targets.Count > 0 ? targets[i % targets.Count] : null;
            Vector2 aimDir = target is not null
                ? (target.Center - player.Center).SafeNormalize(baseDir)
                : baseDir;

            float fanAngle = (i - (streamCount - 1) * 0.5f) * 0.30f;
            Vector2 launchVel = aimDir.RotatedBy(fanAngle) * (encore ? 21f : 19f);

            Projectile.NewProjectile(
                source,
                player.Center,
                launchVel,
                streamType,
                shotDamage,
                knockback,
                player.whoAmI,
                ai0: 0f,
                ai1: encore ? 1f : 0f,
                ai2: target is not null ? target.whoAmI + 1 : 0f);
        }

        int kaltonType = modPlayer.KaltonType;
        int kaltonCount = 0;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.owner == player.whoAmI && proj.type == kaltonType)
            {
                kaltonCount++;
            }
        }

        int maxKaltons = encore ? MaxKaltonsEncore : MaxKaltonsNormal;
        if (modPlayer.AutoKaltonCooldown <= 0 && kaltonCount < maxKaltons)
        {
            modPlayer.AutoKaltonCooldown = AutoKaltonCooldownTicks;
            Vector2 hopVel = KaltonLeap(kaltonCount);
            Projectile.NewProjectile(
                source,
                player.Center,
                hopVel,
                kaltonType,
                damage,
                4f,
                player.whoAmI,
                ai0: 0f,
                ai1: modPlayer.Durability,
                ai2: 0f);
        }
    }

    private List<NPC> FindNearestTargetsToCursor(Player player, Vector2 cursorWorld, int maxCount)
    {
        float maxPlayerRangeSq = AimRange * AimRange;
        List<(NPC Npc, float DistSq)> candidates = new();

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy())
            {
                continue;
            }

            if (Vector2.DistanceSquared(player.Center, npc.Center) > maxPlayerRangeSq)
            {
                continue;
            }

            float cursorDistSq = Vector2.DistanceSquared(cursorWorld, npc.Center);
            if (cursorDistSq <= CursorRange * CursorRange)
                candidates.Add((npc, cursorDistSq));
        }

        candidates.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));

        List<NPC> result = new(Math.Min(maxCount, candidates.Count));
        for (int i = 0; i < candidates.Count && result.Count < maxCount; i++)
        {
            result.Add(candidates[i].Npc);
        }

        return result;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        float wave = 0.5f + 0.5f * MathF.Sin((float)Main.GameUpdateCount * 0.06f);
        Color nameColor = Color.Lerp(new Color(72, 226, 212), new Color(250, 218, 128), wave);

        foreach (TooltipLine line in tooltips)
        {
            if (line.Mod == "Terraria" && line.Name == "ItemName")
            {
                line.OverrideColor = nameColor;
                break;
            }
        }
    }
}
