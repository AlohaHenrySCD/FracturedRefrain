using FracturedRefrain.Common.Items;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Projectiles;

// The owner resolves collisions. Keep the firing stats even if the player changes slots
// or the projectile spawns children long after the original shot.
internal readonly record struct GlitchWeaponSource(int ItemType, int UseTime, int UseAnimation,
    bool IsSummonWeapon, long WeaponId)
{
    internal static GlitchWeaponSource From(Item item) => item.IsAir || !GlitchCurseGlobalItem.CanBeCursed(item) ? default :
        new(item.type, item.useTime, item.useAnimation, GlitchCurseSystem.IsSummonWeapon(item),
            item.GetGlobalItem<GlitchCurseGlobalItem>().WeaponId);

    internal bool Fast => UseTime is > 0 and <= 10 || UseAnimation is > 0 and <= 10;
}

public sealed class GlitchWeaponSourceGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    internal GlitchWeaponSource Weapon { get; private set; }
    internal int SummonBuff { get; private set; }
    private uint? blockedUntil;
    internal bool CoolingDown => blockedUntil is uint until && unchecked((int)(Main.GameUpdateCount - until)) < 0;

    internal void Block(int ticks) => blockedUntil = unchecked(Main.GameUpdateCount + (uint)ticks);

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (Main.netMode == NetmodeID.Server || projectile.owner != Main.myPlayer || !SkyAiWorldSystem.InSky)
            return;

        if (source is IEntitySource_WithStatsFromItem use && use.Player.whoAmI == projectile.owner &&
            !use.Item.accessory && !use.Item.IsAir)
        {
            Weapon = GlitchWeaponSource.From(use.Item);
            if (Weapon.IsSummonWeapon)
                SummonBuff = use.Item.buffType;
        }
        else if (source is EntitySource_Parent { Entity: Projectile parent } && parent.owner == projectile.owner)
        {
            if (!parent.TryGetGlobalProjectile(out GlitchWeaponSourceGlobalProjectile origin))
                return;
            Weapon = origin.Weapon;
            SummonBuff = origin.SummonBuff;
        }
        else if (source is EntitySource_Buff { Entity: Player player } buff && player.whoAmI == projectile.owner &&
            (projectile.minion || projectile.sentry) && (uint)buff.BuffId < Main.buffNoTimeDisplay.Length &&
            Main.buffNoTimeDisplay[buff.BuffId])
            SummonBuff = buff.BuffId;
        else if (source is EntitySource_Parent { Entity: Player owner } && owner.whoAmI == projectile.owner &&
            owner.itemAnimation > 0 && owner.HeldItem.shoot == projectile.type && owner.HeldItem.damage > 0)
            Weapon = GlitchWeaponSource.From(owner.HeldItem);
    }

    // Suppress freshly auto-spawned guardians even before the end-of-tick cleanup.
    public override bool? CanDamage(Projectile projectile) =>
        SkyAiGlitchPlayer.Current is { SummonsStrippedUntilMapSwitch: true } &&
        projectile.owner == Main.myPlayer && (projectile.minion || projectile.sentry) ? false : null;

    internal static bool IgnoresImmunity(Projectile p) =>
        p.usesLocalNPCImmunity && p.localNPCHitCooldown is >= 0 and <= 6 ||
        p.usesIDStaticNPCImmunity && p.idStaticNPCHitCooldown is >= 0 and <= 6 ||
        p.type is ProjectileID.FinalFractal or ProjectileID.LastPrismLaser;
}
