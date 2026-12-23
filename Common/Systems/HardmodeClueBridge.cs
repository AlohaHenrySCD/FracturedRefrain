using FracturedRefrain.Common.Hardmode;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Systems;

public sealed partial class InvestigationWorldSystem
{
    // Both saves have loaded, including the journal's legacy ticket correction.
    public override void PostWorldLoad() => ImportEvidence(Expedition.Records);

    // Expedition.Mark sends one WorldData after this batch. On load, the normal
    // join snapshot carries the result. Boss kills and journal totals never count.
    internal static void ImportEvidence(Record evidence)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Main.hardMode || !ShatteredFirmamentSystem.InMainWorld)
            return;

        void Include(Record required, InvestigationClue clue)
        {
            if ((evidence & required) == required)
                progress.TryRecord(clue);
        }

        Include(Record.Archive, InvestigationClue.ArchiveGap);
        Include(Record.Watch, InvestigationClue.WindowLatches);
        Include(Record.West | Record.East, InvestigationClue.CoastReadings);
        Include(Record.Ticket, InvestigationClue.OldAdmission);
        Include(Record.Reader, InvestigationClue.ChildReader);
        Include(Record.Seam, InvestigationClue.PoweredSeam);
        Include(Record.Message, InvestigationClue.TicketCipher);
        Include(Record.Doll, InvestigationClue.DollCommission);
        Include(Record.Patrol, InvestigationClue.LastPatrol);
        Include(Record.Needle, InvestigationClue.MendingNeedle);
        Include(Record.Patch, InvestigationClue.CottonPatch);
        Include(Record.Order, InvestigationClue.SealedOrder);
    }
}
