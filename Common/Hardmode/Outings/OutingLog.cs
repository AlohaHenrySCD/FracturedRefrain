using System.IO;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class OutingLog : ModSystem
{
    internal const string Prefix = "Mods.FracturedRefrain.Outings.";
    private const string SaveKey = "ParkStamps";
    private const byte All = 0x3f;
    private static byte stamps;
    private static bool refresh;
    internal static bool Has(int index) => index == 6 ? stamps == All :
        (uint)index < 6 && (stamps & (1 << index)) != 0;

    internal static Condition Stamp(int index) => new(Language.GetText(Prefix + "Gate" + index),
        () => Main.hardMode && Has(index) && ShatteredFirmamentSystem.InMainWorld);

    internal static bool Unlock(int index)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Main.hardMode ||
            !ShatteredFirmamentSystem.InMainWorld || (uint)index >= 6 || Has(index))
            return false;
        stamps |= (byte)(1 << index);
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
        else refresh = true;
        Announce("Award" + index);
        if (Has(6)) Announce("Complete");
        return true;
    }

    private static void Announce(string key)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(Prefix + key), Color.Wheat);
        else
            Main.NewText(Language.GetTextValue(Prefix + key), Color.Wheat);
    }

    public override void ClearWorld()
    {
        stamps = 0;
        refresh = false;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (stamps != 0) tag[SaveKey] = stamps;
    }

    public override void LoadWorldData(TagCompound tag) => stamps = (byte)(tag.GetByte(SaveKey) & All);
    public override void NetSend(BinaryWriter writer) => writer.Write(stamps);

    public override void NetReceive(BinaryReader reader)
    {
        byte next = (byte)(reader.ReadByte() & All);
        if (next != stamps) refresh = true;
        stamps = next;
    }

    public override void PostUpdateEverything()
    {
        if (!refresh || Main.netMode == NetmodeID.Server || Main.gameMenu) return;
        refresh = false;
        Recipe.FindRecipes();
    }
}
