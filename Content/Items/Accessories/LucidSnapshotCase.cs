using System.Collections.Generic;
using System.Collections.ObjectModel;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Rarities;
using FracturedRefrain.Common.SeaStation;
using FracturedRefrain.Common.Visuals;
using Terraria;
using Terraria.GameInput;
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

    internal static string Directions()
    {
        if (SeaVisit.Journey == null) return SeaVisit.Text("Missing");
        var mode = PlayerInput.UsingGamepad ? InputMode.XBoxGamepad : InputMode.Keyboard;
        var keys = SeaVisit.Visit.GetAssignedKeys(mode);
        return keys.Count == 0 ? SeaVisit.Text("NoKey")
            : string.Format(SeaVisit.Text(SeaVisit.Inside ? "Return" : "Go"), "[" + keys[0] + "]");
    }

    public override void ModifyTooltips(List<TooltipLine> lines)
    {
        foreach (var line in lines)
            if (line.Mod == "Terraria" && line.Name == "Tooltip1")
                line.Text = Directions();
    }

    public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
    {
        photo = new SeaPrintTooltip(lines, x, y, DisplayName.Value, Directions());
        return true;
    }

    public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset) =>
        photo?.NativeLine(line) ?? true;

    public override void PostDrawTooltip(ReadOnlyCollection<DrawableTooltipLine> lines) => photo = null;

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        var owner = player.GetModPlayer<LucidSnapshotPlayer>();
        owner.WearingPhoto = true;
        owner.ShowCompanion |= !hideVisual;
    }
}
