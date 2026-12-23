using FracturedRefrain.Content.Mounts.SteelShudder;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs.SteelShudder;

internal abstract class VehicleBuff<T> : ModBuff where T : ModMount
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetStaticDefaults() => Main.buffNoTimeDisplay[Type] = Main.buffNoSave[Type] = true;
    public override void Update(Player player, ref int buffIndex)
    {
        player.mount.SetMount(ModContent.MountType<T>(), player);
        player.buffTime[buffIndex] = 10;
    }
}
