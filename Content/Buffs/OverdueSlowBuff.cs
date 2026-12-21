using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class OverdueSlowBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        Main.pvpBuff[Type] = false;
    }

    public override void Update(Player player, ref int buffIndex) =>
        player.GetModPlayer<BlankNotebookPlayer>().Overdue = true;
}
