using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Rarities;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Terraria;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Accessories;

/// <summary>
/// Endgame easter-egg accessory: Reality Is Merely a Suggestion.
/// Keep only this single class in this file so scripts/check_mod.py stays green.
/// </summary>
public sealed class LucidSnapshotCase : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 48;
        Item.height = 44;
        Item.accessory = true;
        Item.rare = ModContent.RarityType<LucidDreamRarity>();
        Item.value = Item.sellPrice(platinum: 2);
    }

    private static string Binding(ModKeybind key)
    {
        var keys = key?.GetAssignedKeys(PlayerInput.UsingGamepad ? InputMode.XBoxGamepad : InputMode.Keyboard);
        string name = keys is { Count: > 0 } ? keys[0] :
            Language.GetTextValue("Mods.FracturedRefrain.Common.LucidSnapshot.Meta.Unbound");
        return $"[{name}]";
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        string drag = Binding(LucidSnapshotKeybinds.DreamDragKey);
        string shutter = Binding(LucidSnapshotKeybinds.RealityShutterKey);
        foreach (TooltipLine line in tooltips)
        {
            if (line.Mod == "Terraria" && line.Name.StartsWith("Tooltip", System.StringComparison.Ordinal))
                line.Text = Regex.Replace(line.Text, @"\[[VC]\]", match => match.Value == "[V]" ? drag : shutter);
        }
    }

    private LucidLetterTooltip _letter;

    public override ModItem Clone(Item item)
    {
        var clone = (LucidSnapshotCase)base.Clone(item);
        clone._letter = null;
        return clone;
    }

    public override bool PreDrawTooltip(ReadOnlyCollection<TooltipLine> lines, ref int x, ref int y)
    {
        _letter = LucidLetterTooltip.DrawLetter(lines, x, y, DisplayName.Value,
            Binding(LucidSnapshotKeybinds.DreamDragKey), Binding(LucidSnapshotKeybinds.RealityShutterKey));
        return true;
    }

    public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset) =>
        _letter?.DrawNativeLine(line) ?? true;

    public override void PostDrawTooltip(ReadOnlyCollection<DrawableTooltipLine> lines) =>
        _letter = null;

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        if (Common.SeaStation.SeaVisit.Inside) return;
        var mp = player.GetModPlayer<LucidSnapshotPlayer>();
        mp.Equipped = true;
        mp.HideSkyVisual = hideVisual;

        player.GetDamage(DamageClass.Generic) += 0.35f;
        player.GetCritChance(DamageClass.Generic) += 20f;
        player.GetAttackSpeed(DamageClass.Generic) += 0.20f;
    }
}
