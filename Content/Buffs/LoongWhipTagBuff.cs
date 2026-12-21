using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs;

public sealed class LoongWhipTagBuff : ModBuff
{
    public override void SetStaticDefaults() => BuffID.Sets.IsATagBuff[Type] = true;
}
