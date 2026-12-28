using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Common.Hardmode.Outings;
using FracturedRefrain.Common.Systems;

static void Check(bool passed, string test)
{
    if (!passed) throw new Exception(test);
}

for (int state = -1; state <= 12; state++)
{
    Check(!ExpeditionRules.Connected(state, true), "terminating clients cannot act or file evidence");
    Check(ExpeditionRules.Connected(state, false) == (state == 10), "only joined players can act");
}
Check(ExpeditionRules.ShowCard(false, false, true) && !ExpeditionRules.ShowCard(true, false, true)
    && ExpeditionRules.ShowCard(true, true, true) && !ExpeditionRules.ShowCard(false, true, false),
    "carried card reacts once, explicit request can replay");

for (int old = 0; old < 64; old++)
{
    byte restored = OutingStamps.Restore(old);
    Check((restored & old) == old && (restored & 7) == (old & 7), "preserve legacy wins");
    Check(OutingStamps.Restore(restored) == restored, "repeat load");
}
Check(OutingStamps.Pair(0) == 9 && OutingStamps.Pair(1) == 18 && OutingStamps.Pair(2) == 36, "six stamps");

for (int tier = 0; tier < 3; tier++)
{
    var round = new MirrorCircuit();
    byte[][] steps = tier switch
    {
        0 => [[0, 0, 0], [1, 0, 0], [1, 1, 0]],
        1 => [[0, 0, 1], [1, 0, 0]],
        _ => [[0, 0, 0, 2, 3, 3], [1, 0, 0, 2, 2, 3], [1, 1, 0, 2, 2, 2]]
    };
    foreach (byte[] step in steps)
    {
        step.CopyTo(round.Direction, 0);
        for (int tick = 0; tick < MirrorCircuit.Exposure; tick++)
        {
            round.Expose(tier);
            for (int mirror = 0; mirror < 6; mirror++)
                if (round.Clouded(mirror)) round.Click(mirror, true);
        }
    }
    Check(round.Finished, $"tier {tier + 1} can finish solo");
}

var circuit = new MirrorCircuit();
for (int i = 0; i < 60; i++) circuit.Expose(0);
circuit.Click(0, true);
Check(circuit.Direction[0] == 3, "reverse wrap");
for (int i = 0; i < 60; i++) circuit.Expose(0);
Check(circuit.Charge[0] == 50, "slow decay");
circuit.Click(0);
for (int i = 0; i < 120; i++) circuit.Expose(0);
Check(circuit.Clouded(0) && circuit.Charge[0] == 120, "fog pauses");
circuit.Click(0, true);
for (int i = 0; i < 120; i++) circuit.Expose(0);
circuit.Click(0);
for (int i = 0; i < 60; i++) circuit.Expose(0);
Check(circuit.Charge[0] == 240, "lit stays lit");
using var stream = new MemoryStream();
circuit.Send(new BinaryWriter(stream));
Check(stream.Length == 22, "frozen mirror snapshot");
stream.Position = 0;
var late = new MirrorCircuit();
late.Receive(new BinaryReader(stream));
Check(late.Direction.SequenceEqual(circuit.Direction) && late.Revision.SequenceEqual(circuit.Revision)
    && late.Charge.SequenceEqual(circuit.Charge), "join snapshot");

foreach (float ui in new[] { .75f, 1f, 1.25f, 1.5f })
foreach (var (w, h) in new[] { (800, 600), (1280, 720), (1920, 1080) })
foreach (bool low in new[] { false, true })
{
    var (x, y, scale) = TicketLayout.Dock(w / ui, h / ui, w / ui, low ? h / ui : 0);
    Check(Math.Abs((x + 480 * scale + 16) * ui - w) < .01 && y >= 15.99, "dock");
    for (int i = 0; i < 3; i++)
    {
        float px = (x + TicketLayout.XAt(i) * scale) * ui, py = (y + TicketLayout.YAt(i) * scale) * ui;
        Check(px > 0 && px < w && py > 0 && py < h, "visible button");
        Check(Math.Abs((MathF.Round(px) / ui - x) / scale - TicketLayout.XAt(i)) < 1 &&
            Math.Abs((MathF.Round(py) / ui - y) / scale - TicketLayout.YAt(i)) < 1, "mouse roundtrip");
    }
}

var clues = new InvestigationProgress(0);
for (int i = 1; i <= 18; i++)
{
    if (i == 6) continue;
    Check(clues.TryRecord((InvestigationClue)i) && !clues.TryRecord((InvestigationClue)i), "idempotent evidence");
    Check(clues.CanEnterReality == (i >= 10) && clues.CanReachTrueEnding == (i >= 15), "route without 06");
}

// Integration guards for tML hooks that need a live Player to execute.
string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../Common/Hardmode"));
JournalTests.Run(root);
string Source(string name) => File.ReadAllText(Path.Combine(root, name + ".cs"));
string investigation = Source("Investigation");
Check(Source("../Net/PacketHandler").Contains("Hardmode.Expedition.Connected(whoAmI)") &&
    Source("Expedition").Contains("ExpeditionRules.Connected(client.State, client.PendingTermination)") &&
    investigation.Contains("Main.netMode == NetmodeID.Server && !Connected(p.whoAmI)"), "both connection gates");
string ticket = Source("TicketOverlay");
Check(ticket.IndexOf("player.mouseInterface = true") >= 0 &&
    ticket.IndexOf("player.mouseInterface = true") < ticket.IndexOf("if (Expedition.Has(Record.Message)) return;"),
    "read-only overlay blocks clicks");
Check(investigation.Contains("player.armor[slot]") && investigation.Contains("Carries<BarnabyCard>") &&
    Source("Foundry/Office").Contains("Carries<EmployeeBadge>"), "accessory hooks");
Check(investigation.Contains("PostUpdatePlayers") && investigation.Contains("TicketSeen") &&
    investigation.Contains("NeedleSeen"), "inventory hooks");
Check(!investigation.Contains("IsShimmerVariant") && investigation.Contains("BookshelfOpen && entrance.Contains"), "Fer and shaft");
Check(!Source("Outings/ParkAlbum").Contains("Main.UIScale") &&
    !Source("InquiryJournal").Contains("HeldItem.ModItem: ReaderIndex"), "UI regressions");
Console.WriteLine("Park and inquiry regressions passed.");
