using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.VanillaBalance.Armor.ArmorBalanceItem;

namespace FracturedRefrain.Common.VanillaBalance.Armor;

public sealed class ArmorBalanceBuff : GlobalBuff
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void ModifyBuffText(int type, ref string buffName, ref string tip, ref int rare)
    {
        tip = type switch
        {
            >= BuffID.BeetleEndurance1 and <= BuffID.BeetleEndurance3 =>
                Text("BeetleEndurance", 10 * (type - BuffID.BeetleEndurance1 + 1)),
            >= BuffID.BeetleMight1 and <= BuffID.BeetleMight3 =>
                Text("BeetleMight", 10 * (type - BuffID.BeetleMight1 + 1), 5 * (type - BuffID.BeetleMight1 + 1)),
            >= BuffID.SolarShield1 and <= BuffID.SolarShield3 => Text("SolarShield"),
            >= BuffID.NebulaUpDmg1 and <= BuffID.NebulaUpDmg3 =>
                Text("NebulaDamage", 7.5f * (type - BuffID.NebulaUpDmg1 + 1)),
            >= BuffID.NebulaUpLife1 and <= BuffID.NebulaUpLife3 =>
                Text("NebulaLife", type == BuffID.NebulaUpLife3 ? 5 : 2 * (type - BuffID.NebulaUpLife1 + 1)),
            >= BuffID.NebulaUpMana1 and <= BuffID.NebulaUpMana3 =>
                Text("NebulaMana", 5 * (type - BuffID.NebulaUpMana1 + 1)),
            _ => tip
        };
    }
}
