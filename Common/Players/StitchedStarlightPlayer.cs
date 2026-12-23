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
    internal override float EncoreMultiplier => 1.2f;
    protected override float TransferFraction => 0.30f;

    protected override bool Revives(Projectile kalton) =>
        kalton.ModProjectile is StitchedKalton companion && companion.TryRevive();

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        // Grand Encore takes priority if a player switches valises during an active domain.
        if (Player.whoAmI == Main.myPlayer && !Player.GetModPlayer<StarryEncorePlayer>().HasActiveDomain())
            base.ModifyHurt(ref modifiers);
    }
}
