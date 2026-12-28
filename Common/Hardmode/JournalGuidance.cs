using FracturedRefrain.Common.Systems;
using Clue = FracturedRefrain.Common.Systems.InvestigationClue;

namespace FracturedRefrain.Common.Hardmode;

internal static class JournalGuidance
{
    // The shared clues decide what is missing. Evidence and the local reader hint
    // decide which step is possible, without crediting a kill or a single coast.
    internal static string Next(InvestigationProgress clues, Record records, bool mechs, bool foundry,
        bool golem, bool spared, string reader)
    {
        if (clues.Total < 9 || clues.CanReachTrueEnding) return null;
        bool Has(Record flags) => (records & flags) == flags;

        // Skipping Zero Seven leaves at most thirteen clues in a new world.
        if (!Has(Record.Engineer)) return mechs ? "RingBell" : "Mechs";
        if (!clues.HasClue(Clue.OldAdmission))
        {
            if (!Has(Record.Captain)) return "Whistle";
            // Until the archive is open ReaderHint cannot distinguish a lost ball from one in hand.
            if (!clues.HasClue(Clue.ArchiveGap)) return "Shelf";
            return reader == "Missing" ? "ReplaceBall" : "Ball";
        }
        if (foundry && !clues.HasClue(Clue.DollCommission)) return "Office";
        if (foundry && !clues.HasClue(Clue.LastPatrol)) return "Badge";
        if (!clues.HasClue(Clue.CoastReadings))
            return Has(Record.West) ? "East" : Has(Record.East) ? "West" : "Coasts";
        if (!clues.HasClue(Clue.PoweredSeam)) return "Probe";
        if (foundry && mechs && !clues.HasClue(Clue.SealedOrder)) return "Manifest";
        if (Has(Record.Order) && !clues.HasClue(Clue.MendingNeedle)) return "GiantNeedle";
        if (!clues.HasClue(Clue.ArchiveGap)) return "Shelf";
        if (!clues.HasClue(Clue.WindowLatches)) return "Latches";

        // Reuse ReaderHint's inventory and library checks, including old worlds.
        if (golem && Has(Record.Archive | Record.Captain) && !clues.HasClue(Clue.ChildReader))
        {
            if (reader is "NeedNotebook" or "CopyPage" or "RestorePage") return reader;
            if (!clues.HasClue(Clue.TicketCipher))
                return reader switch { "Missing" => "ReplaceBall", "Shimmer" => "Ball", _ => "Align" };
            if (Has(Record.Message)) return reader == "LostShelf" ? reader : "Shaft";
        }
        if (Has(Record.Reader | Record.Seam) && !clues.HasClue(Clue.CottonPatch)) return "Focus";

        if (spared && !clues.HasClue(Clue.AzureLoongFate)) return "Travel6";
        for (int id = 1; id <= 5; id++)
            if (!clues.HasClue((Clue)id)) return "Travel" + id;

        if (!golem && !clues.HasClue(Clue.ChildReader)) return "Golem";
        if (!foundry && (!clues.HasClue(Clue.DollCommission) || !clues.HasClue(Clue.LastPatrol) ||
            !clues.HasClue(Clue.SealedOrder))) return "Build";
        return null;
    }
}
