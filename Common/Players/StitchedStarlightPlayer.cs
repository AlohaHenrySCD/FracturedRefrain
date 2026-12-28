using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Content.Projectiles;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class StitchedStarlightPlayer : StarryEncorePlayer
{
    internal override int ValiseType => ModContent.ItemType<StitchedStarlightValise>();
    internal override int DomainType => ModContent.ProjectileType<StitchedStarryDomain>();
    internal override int KaltonType => ModContent.ProjectileType<StitchedKalton>();
    internal override int BlastType => ModContent.ProjectileType<StitchedStardust>();
    internal override float Durability => 150f;
    internal override float EncoreMultiplier => NightWatchRules.EncoreMultiplier;
    protected override float TransferFraction => 0.30f;

    internal bool HasFreeSlot()
    {
        float used = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Player.whoAmI && p.minion)
                used += p.minionSlots;
        return used + 1 <= Player.maxMinions;
    }

    public override void PostUpdate()
    {
        base.PostUpdate();
        if (Player.whoAmI != Main.myPlayer || Player.ownedProjectileCounts[KaltonType] == 0)
            return;

        // Reserve even fractional slots used by other summons. Keep paid Kaltons first.
        float available = Player.maxMinions;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Player.whoAmI && p.minion && p.type != KaltonType)
                available -= p.minionSlots;

        bool encore = HasActiveDomain();
        available = NightWatchRules.SlotBudget(available, encore);
        for (int paid = 1; paid >= 0; paid--)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != Player.whoAmI || p.type != KaltonType || p.minionSlots != paid)
                    continue;
                int slot = NightWatchRules.AssignSlot(ref available, encore);
                if (slot < 0)
                    p.Kill();
                else if (slot != paid)
                    ((StitchedKalton)p.ModProjectile).SetSlot(slot == 1);
            }
        }
    }

    protected override bool Revives(Projectile kalton) =>
        kalton.ModProjectile is StitchedKalton companion && companion.TryRevive();

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        // Grand Encore takes priority if a player switches valises during an active domain.
        if (Player.whoAmI == Main.myPlayer && !Player.GetModPlayer<StarryEncorePlayer>().HasActiveDomain())
            base.ModifyHurt(ref modifiers);
    }
}
