using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Weapons;

public sealed class StitchedStarlightValise : StarryEncoreValise
{
    protected override int EncoreCooldownTicks => 720;
    protected override int AutoKaltonCooldownTicks => 15;
    protected override int MaxKaltonsNormal => 3;
    protected override int MaxKaltonsEncore => 3;
    protected override float AimRange => 960f;
    protected override float CursorRange => 288f;
    protected override StarryEncorePlayer State(Player player) => player.GetModPlayer<StitchedStarlightPlayer>();
    protected override Vector2 KaltonLeap(int count) => new((count - 1) * 6f, -6.5f);

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.damage = 64;
        Item.crit = 8;
        Item.mana = 10;
        Item.useTime = Item.useAnimation = 15;
        Item.rare = ItemRarityID.Red;
        Item.value = 0;
        Item.shoot = ModContent.ProjectileType<StitchedStarlightStream>();
    }

    // The magic modifier already contains Generic. Add only the summon-specific modifier.
    public override void ModifyWeaponDamage(Player player, ref StatModifier damage) =>
        damage = damage.CombineWith(player.GetDamage(DamageClass.Summon));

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
