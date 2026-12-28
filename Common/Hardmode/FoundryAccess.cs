using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ID;
using System.IO;
using FracturedRefrain.Common.Systems;

namespace FracturedRefrain.Common.Hardmode;

// The four patterns and the pump stay learned even if the corresponding workshop is dismantled.
public sealed class FoundryAccess : ModSystem
{
    private static byte learned;
    internal const int Pump = 4;

    internal static bool Has(int index) => index is >= 0 and <= Pump && (learned & (1 << index)) != 0;
    internal static void Learn(int index)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            index is < 0 or > Pump || Has(index))
            return;
        learned |= (byte)(1 << index);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        else
            Recipe.FindRecipes();
    }

    public static Condition Weapon(int index) => new(Language.GetText($"Mods.FracturedRefrain.Foundry.Pattern{index}"),
        () => Main.hardMode && Has(index));
    public static Condition Armor => new(Language.GetText("Mods.FracturedRefrain.Foundry.Pump"),
        () => NPC.downedMechBossAny && Has(Pump));

    public override void ClearWorld() => learned = 0;
    public override void SaveWorldData(TagCompound tag)
    {
        if (learned != 0)
            tag["SeventhFoundryPatterns"] = learned;
    }
    public override void LoadWorldData(TagCompound tag) => learned = tag.GetByte("SeventhFoundryPatterns");
    public override void NetSend(BinaryWriter writer) => writer.Write(learned);
    public override void NetReceive(BinaryReader reader)
    {
        byte previous = learned;
        learned = reader.ReadByte();
        if (Main.netMode == NetmodeID.MultiplayerClient && learned != previous)
            Recipe.FindRecipes();
    }
}
