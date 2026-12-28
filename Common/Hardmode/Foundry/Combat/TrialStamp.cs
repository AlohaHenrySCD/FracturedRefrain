using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Hardmode.ForgeArms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed class TrialStamp : GlobalItem
{
    // One value field. The default memberwise clone preserves the stamp on inventory moves and reforges.
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(Item entity, bool lateInstantiation) => entity.ModItem is ForgeWeapon;
    private bool stamped;

    internal static bool IsStamped(Item item) =>
        item.ModItem is ForgeWeapon && item.TryGetGlobalItem(out TrialStamp stamp) && stamp.stamped;

    internal static void Inherit(Item input, Item output)
    {
        if (IsStamped(input))
            output.GetGlobalItem<TrialStamp>().stamped = true;
    }

    public override void OnSpawn(Item item, IEntitySource source)
    {
        // DropItemInstanced runs OnSpawn before sending the item to each participant.
        if (Main.netMode != NetmodeID.MultiplayerClient && source is EntitySource_Loot { Entity: NPC { ModNPC: WeaponBlank } })
            stamped = true;
    }

    public override void SaveData(Item item, TagCompound tag)
    {
        if (stamped) tag["Trial"] = true;
    }

    public override void LoadData(Item item, TagCompound tag) => stamped = tag.GetBool("Trial");
    public override void NetSend(Item item, BinaryWriter writer) => writer.Write(stamped);
    public override void NetReceive(Item item, BinaryReader reader) => stamped = reader.ReadBoolean();

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (stamped)
            tooltips.Add(new TooltipLine(Mod, "TrialStamp", Language.GetTextValue(FurnaceTrial.Prefix + "Stamp"))
                { OverrideColor = Color.Gold });
    }
}

public sealed class FurnaceParticipant : ModPlayer
{
    public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item) => !TrialStamp.IsStamped(item);
    public override void PlayerDisconnect() => FurnaceTrial.Remove(Player);
}
