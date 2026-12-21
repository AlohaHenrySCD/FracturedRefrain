using FracturedRefrain.Common.Players;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class FadedDraftBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }

    public override void Update(Player player, ref int buffIndex) =>
        player.GetModPlayer<BlankNotebookPlayer>().Faded = true;
}
