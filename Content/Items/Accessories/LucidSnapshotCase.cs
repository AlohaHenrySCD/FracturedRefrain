using System.Collections.Generic;
using System.Text.RegularExpressions;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Rarities;
using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.GameInput;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Accessories;

/// <summary>
/// Endgame easter-egg accessory: Lucid Snapshot Case.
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

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        var mp = player.GetModPlayer<LucidSnapshotPlayer>();
        mp.Equipped = true;
        mp.HideSkyVisual = hideVisual;

        player.GetDamage(DamageClass.Generic) += 0.35f;
        player.GetCritChance(DamageClass.Generic) += 20f;
        player.GetAttackSpeed(DamageClass.Generic) += 0.20f;
    }
}
