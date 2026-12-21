using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class CinderMarkBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = Main.buffNoSave[Type] = true;
        BuffID.Sets.IsATagBuff[Type] = true;
    }
}
