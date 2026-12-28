using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class StitchedStarlightValise : StarryEncoreValise
{
    protected override int EncoreCooldownTicks => 720;
    protected override int AutoKaltonCooldownTicks => 15;
    protected override int MaxKaltonsNormal => NightWatchRules.NormalLimit;
    protected override int MaxKaltonsEncore => 5;
    protected override float AimRange => 960f;
    protected override float CursorRange => 288f;
    protected override StarryEncorePlayer State(Player player) => player.GetModPlayer<StitchedStarlightPlayer>();
    protected override Vector2 KaltonLeap(int count) => new((count - 1) * 6f, -6.5f);

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 125;
        Item.crit = 8;
        Item.mana = 10;
        Item.useTime = Item.useAnimation = 15;
        Item.rare = ItemRarityID.Red;
        Item.value = 0;
        Item.shoot = ModContent.ProjectileType<StitchedStarlightStream>();
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        var state = player.GetModPlayer<StitchedStarlightPlayer>();
        // The opening cast alone fills the encore. Failed revivals must cost a companion.
        if (player.altFunctionUse != 2 && (state.HasActiveDomain() || !state.HasFreeSlot()))
            state.AutoKaltonCooldown = System.Math.Max(1, state.AutoKaltonCooldown);
        return base.Shoot(player, source, position, velocity, type, damage, knockback);
    }

    public override bool CanUseItem(Player player)
    {
        bool encore = player.altFunctionUse == 2;
        if (encore && State(player).EncoreCooldown > 0)
            return false;

        Item.UseSound = encore ? null : SoundID.Item117 with { Volume = 0.55f, Pitch = -0.15f, PitchVariance = 0.2f };
        return true;
    }

    // Keep the prefixed mana cost and normal cast speed intact between uses.
    public override float UseTimeMultiplier(Player player) => player.altFunctionUse == 2 ? 18f / Item.useTime : 1f;
    public override float UseAnimationMultiplier(Player player) => player.altFunctionUse == 2 ? 18f / Item.useAnimation : 1f;
}
