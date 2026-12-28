using FracturedRefrain.Common.Hardmode.Arsenal;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

public sealed partial class WardrobePlayer
{
    private int manualDelay;

    private void AddPressure(bool hurt)
    {
        if (furnace > 0) return;
        heat = MachineRules.Pressure(heat, hurt);
        if (heat >= 100) Ignite();
    }

    private void Ignite()
    {
        heat = 0;
        furnace = 480;
        manualDelay = 1200;
        Notify("Fired");
    }

    private int lastAnimation;

    public override void PostItemCheck()
    {
        if (!Owner) return;
        int before = lastAnimation;
        lastAnimation = Player.itemAnimation;
        if (Set == Suit.Masque) TryClaw(before, lastAnimation);
        if (Set != Suit.Heavy || furnace <= 0) return;
        Item item = Player.HeldItem;
        if (!MachineRules.Swing(before, lastAnimation, item.CountsAsClass(DamageClass.Melee), item.damage)) return;
        Vector2 aim = (Main.MouseWorld - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction);
        Projectile.NewProjectile(Player.GetSource_ItemUse(item), Player.Center, aim * 19,
            ModContent.ProjectileType<MachineWave>(), (int)Player.GetTotalDamage(DamageClass.Melee).ApplyTo(108),
            4, Player.whoAmI);
    }

    public override void ModifyShootStats(Item item, ref Vector2 position, ref Vector2 velocity,
        ref int type, ref int damage, ref float knockback)
    {
        if (!Owner || Set != Suit.Magnet || !item.CountsAsClass(DamageClass.Ranged) || Player.altFunctionUse == 2 &&
            item.ModItem is ReverseEngineering) return;
        if (surge > 0) velocity *= 1.12f;
    }

    public override bool Shoot(Item item, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (Owner && Set == Suit.Magnet && MachineRules.Charged(charge) && item.CountsAsClass(DamageClass.Ranged) &&
            !(Player.altFunctionUse == 2 && item.ModItem is ReverseEngineering))
        {
            charge = 0;
            Projectile.NewProjectile(source, position, velocity.SafeNormalize(Vector2.UnitX * Player.direction) * 16,
                ModContent.ProjectileType<MachineWave>(), (int)(damage * 1.6f), knockback, Player.whoAmI, 1);
        }
        return true;
    }
}
