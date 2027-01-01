using System.Collections.ObjectModel;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Rarities;
using FracturedRefrain.Common.SeaStation;
using FracturedRefrain.Common.Visuals;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Accessories;

// Keep the original internal name so a photograph replaces each existing case.
public sealed class LucidSnapshotCase : ModItem
{
    private SeaPrintTooltip photo;

    public override void SetDefaults()
    {
        Item.width = 48;
        Item.height = 40;
        Item.accessory = true;
        Item.rare = ModContent.RarityType<LucidDreamRarity>();
        Item.value = Item.sellPrice(platinum: 2);
    }

    public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
    {
        photo = new SeaPrintTooltip(lines, x, y, DisplayName.Value);
        return true;
    }

    public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset) =>
        photo?.NativeLine(line) ?? true;

    public override void PostDrawTooltip(ReadOnlyCollection<DrawableTooltipLine> lines) => photo = null;

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        if (SeaVisit.Inside) return;
        var owner = player.GetModPlayer<LucidSnapshotPlayer>();
        owner.Equipped = true;
        owner.HideSkyVisual = hideVisual;
        player.GetDamage(DamageClass.Generic) += .35f;
        player.GetCritChance(DamageClass.Generic) += 20f;
        player.GetAttackSpeed(DamageClass.Generic) += .20f;
    }
}
