using System;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

/// <summary>
/// Tracks per-player cooldowns, domain presence, and 70% Kalton damage transfer
/// for <see cref="StarryEncoreValise"/> without introducing any custom packets.
/// </summary>
public class StarryEncorePlayer : ModPlayer
{
    // Each valise has its own player instance, projectile types and cooldowns.
    internal virtual int ValiseType => ModContent.ItemType<StarryEncoreValise>();
    internal virtual int DomainType => ModContent.ProjectileType<PlayerStarryDomain>();
    internal virtual int KaltonType => ModContent.ProjectileType<PlayerKalton>();
    internal virtual int BlastType => ModContent.ProjectileType<PlayerStarryBlast>();
    internal virtual float Durability => PlayerKalton.MaxDurability;
    internal virtual float EncoreMultiplier => 1.65f;
    protected virtual float TransferFraction => 0.7f;
    protected virtual bool Revives(Projectile kalton) => Main.rand.NextBool(2);

    public int EncoreCooldown;
    public int AutoKaltonCooldown;
    public int KaltonSustainTimer;

    // Client-only transfer beam visual state.
    public Vector2 TransferLineTargetPos;
    public int TransferLineTimer;

    private int _pendingTransferKaltonWhoAmI = -1;

    public override void PreUpdate()
    {
        if (EncoreCooldown > 0)
        {
            EncoreCooldown--;
        }

        if (AutoKaltonCooldown > 0)
        {
            AutoKaltonCooldown--;
        }

        if (TransferLineTimer > 0)
        {
            TransferLineTimer--;
        }

        _pendingTransferKaltonWhoAmI = -1;
    }

    public override void PostUpdate()
    {
        bool holdingValise = Player.HeldItem is not null
            && !Player.HeldItem.IsAir
            && Player.HeldItem.type == ValiseType;

        if (holdingValise || HasActiveDomain())
        {
            KaltonSustainTimer = 300;
        }
        else if (KaltonSustainTimer > 0)
        {
            KaltonSustainTimer--;
        }
    }

    public override void UpdateDead()
    {
        AutoKaltonCooldown = 0;
        KaltonSustainTimer = 0;
        TransferLineTimer = 0;
        _pendingTransferKaltonWhoAmI = -1;
    }

    public bool HasActiveDomain()
    {
        int domainType = DomainType;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.owner == Player.whoAmI && proj.type == domainType)
            {
                return true;
            }
        }

        return false;
    }

    private Projectile FindLowestDurabilityKalton()
    {
        int kaltonType = KaltonType;
        Projectile best = null;
        float lowestDurability = float.MaxValue;

        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (proj.owner != Player.whoAmI || proj.type != kaltonType || proj.ai[1] <= 0f)
            {
                continue;
            }

            if (proj.ai[1] < lowestDurability)
            {
                lowestDurability = proj.ai[1];
                best = proj;
            }
        }

        return best;
    }

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (Player.whoAmI != Main.myPlayer || !HasActiveDomain())
        {
            return;
        }

        Projectile kalton = FindLowestDurabilityKalton();
        if (kalton is null)
        {
            return;
        }

        _pendingTransferKaltonWhoAmI = kalton.whoAmI;
        modifiers.FinalDamage *= 1f - TransferFraction;
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (Player.whoAmI != Main.myPlayer)
        {
            return;
        }

        int kaltonIdx = _pendingTransferKaltonWhoAmI;
        _pendingTransferKaltonWhoAmI = -1;
        if ((uint)kaltonIdx >= Main.maxProjectiles)
        {
            return;
        }

        Projectile kalton = Main.projectile[kaltonIdx];
        if (!kalton.active
            || kalton.type != KaltonType
            || kalton.owner != Player.whoAmI
            || kalton.ai[1] <= 0f)
        {
            return;
        }

        int transferredDamage = Math.Max(1, (int)MathF.Round(info.Damage * (TransferFraction / (1f - TransferFraction))));
        kalton.ai[1] -= transferredDamage;

        if (Main.netMode != NetmodeID.Server)
        {
            TransferLineTargetPos = kalton.Center;
            TransferLineTimer = 22;
            SoundEngine.PlaySound(SoundID.Item25 with { Volume = 0.58f, Pitch = 0.32f }, kalton.Center);

            for (int i = 0; i < 8; i++)
            {
                Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
                int dustType = i % 2 == 0 ? DustID.Enchanted_Gold : DustID.DungeonSpirit;
                Dust d = Dust.NewDustPerfect(kalton.Center, dustType, dir * Main.rand.NextFloat(2f, 4.5f), 80, default, 1.15f);
                d.noGravity = true;
            }
        }

        if (kalton.ai[1] <= 0f)
        {
            kalton.ai[1] = 0f;
            int blastDamage = Math.Max(1, (int)MathF.Round(kalton.damage * 1.8f));
            Projectile.NewProjectile(
                Player.GetSource_Misc("StarryEncoreTransfer"),
                kalton.Center,
                Vector2.Zero,
                BlastType,
                blastDamage,
                7f,
                Player.whoAmI,
                ai0: 260f);

            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Item27 with { Volume = 0.72f, Pitch = 0.18f }, kalton.Center);
            }

            if (Revives(kalton))
            {
                kalton.ai[1] = Durability;
                kalton.ai[2] = 24f;
                kalton.timeLeft = 1800;
                kalton.netUpdate = true;
            }
            else
            {
                kalton.Kill();
            }
        }
        else
        {
            kalton.netUpdate = true;
        }
    }
}
