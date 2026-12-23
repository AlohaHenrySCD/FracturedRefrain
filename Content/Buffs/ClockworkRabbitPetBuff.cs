using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class ClockworkRabbitPetBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.vanityPet[Type] = true;
        Main.buffNoTimeDisplay[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex)
    {
        player.buffTime[buffIndex] = 18000;
        int type = ModContent.ProjectileType<ClockworkRabbitPet>();
        if (player.whoAmI == Main.myPlayer && !player.dead && player.ownedProjectileCounts[type] == 0)
            Projectile.NewProjectile(player.GetSource_Buff(buffIndex), player.Center, Vector2.Zero,
                type, 0, 0f, player.whoAmI);
    }
}
