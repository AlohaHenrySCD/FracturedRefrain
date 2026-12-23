using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Items;

public sealed class ReaderIndexMarginalia : GlobalItem
{
    public override bool AppliesToEntity(Item entity, bool lateInstantiation) => entity.ModItem is ReaderIndex;

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        tooltips.Add(new TooltipLine(Mod, "OfficeNote",
            Language.GetTextValue("Mods.FracturedRefrain.IndexMargin.OfficeNote")));
    }
}
