using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class ThunderInfusionBuff : ModBuff
{
    public override void Update(Player player, ref int buffIndex) =>
        player.GetModPlayer<AzureLoongPlayer>().thunderInfused = true;
}
