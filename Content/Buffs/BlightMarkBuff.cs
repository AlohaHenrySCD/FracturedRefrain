using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class BlightMarkBuff : ModBuff
{
    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = Main.buffNoSave[Type] = true;
        BuffID.Sets.IsATagBuff[Type] = true;
    }
}
