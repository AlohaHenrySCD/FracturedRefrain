using System.Collections.Generic;
using FracturedRefrain.Content.Items.Weapons;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Items;

public sealed class ThunderElementGlobalItem : GlobalItem
{
    // TODO: 雷属性元素联动机制待后续扩展
    public static bool IsThunderWeapon(int type) =>
        type == ModContent.ItemType<LoongScaleWhip>() || type == ModContent.ItemType<ThunderboltBlade>()
        || type == ModContent.ItemType<BallLightningRifle>() || type == ModContent.ItemType<BallLightningTome>();

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (IsThunderWeapon(item.type))
            tooltips.Add(new TooltipLine(Mod, "ThunderElement", Language.GetTextValue("Mods.FracturedRefrain.Common.ThunderElement")));
    }
}
