using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class UndyingReliquaryBuff : ModBuff
{
    public override void SetStaticDefaults() =>
        Main.buffNoSave[Type] = Main.buffNoTimeDisplay[Type] = true;

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<UndyingMiniWyrm>()] > 0)
            player.buffTime[buffIndex] = 18000;
        else
            player.DelBuff(buffIndex--);
    }
}
