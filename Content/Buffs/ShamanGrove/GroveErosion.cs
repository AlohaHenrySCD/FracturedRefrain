using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs.ShamanGrove;

public sealed class GroveErosion : ModBuff
{
    public override string LocalizationCategory => "ShamanGrove";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
    }
}

public sealed class MiasmaWard : ModBuff
{
    public override string LocalizationCategory => "ShamanGrove";

    public override void Update(Player player, ref int buffIndex) =>
        player.buffImmune[ModContent.BuffType<GroveErosion>()] = true;
}
