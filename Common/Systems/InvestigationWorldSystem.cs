using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems;

public sealed partial class InvestigationWorldSystem : ModSystem
{
    private const string SaveKey = "InvestigationClues";
    private static InvestigationProgress progress;
    private static InvestigationProgress Current => ShatteredFirmamentSystem.InMainWorld ? progress : default;

    public static bool HasClue(InvestigationClue clue) => Current.HasClue(clue);
    public static bool HasAllClues => Current.HasAllClues;
    public static bool CanEnterReality => Current.CanEnterReality;
    public static bool CanReachTrueEnding => Current.CanReachTrueEnding;
    internal static InvestigationHint GuideHint => Current.GuideHint;

    // Call only after the authoritative gameplay condition has been verified.
    public static bool TryRecord(InvestigationClue clue) => RecordVerified(clue, redemption: false);

    // Reserved for the authoritative post-Moon Lord challenge completion, never a client request.
    internal static bool TryRedeemAzureLoongClue() => RecordVerified(InvestigationClue.AzureLoongFate, redemption: true);

    private static bool RecordVerified(InvestigationClue clue, bool redemption)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld)
            return false;
        if (clue == InvestigationClue.AzureLoongFate &&
            !AzureLoongRules.CanRecord06(AzureLoongWorldSystem.Fate, redemption, NPC.downedMoonlord))
            return false;
        if (!progress.TryRecord(clue))
            return false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
        return true;
    }

    public override void ClearWorld() => progress = default;

    public override void SaveWorldData(TagCompound tag)
    {
        // During travel, Current may already point at the destination while saving the source.
        if (progress.Mask != 0)
            tag[SaveKey] = progress.Mask;
    }

    public override void LoadWorldData(TagCompound tag) =>
        progress = ShatteredFirmamentSystem.InMainWorld ? new InvestigationProgress(tag.GetInt(SaveKey)) : default;

    public override void NetSend(BinaryWriter writer) => writer.Write(Current.Mask);

    public override void NetReceive(BinaryReader reader) => progress = new InvestigationProgress(reader.ReadInt32());
}
