using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Common.Systems;

internal static class JournalTests
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    internal static void Run(string root)
    {
        const Record all = (Record)ushort.MaxValue;
        // 07..18 in the same order as the numbered pages. One shore never counts.
        Record[] required = [Record.Archive, Record.Watch, Record.West | Record.East, Record.Ticket,
            Record.Reader, Record.Seam, Record.Message, Record.Doll, Record.Patrol, Record.Needle,
            Record.Patch, Record.Order];
        var keys = new HashSet<string>();
        string Lead(Record records, int travel = 0, string reader = "Archivist", bool mechs = true,
            bool foundry = true, bool golem = true, bool spared = false)
        {
            int mask = travel;
            for (int i = 0; i < required.Length; i++)
                if ((records & required[i]) == required[i]) mask |= 1 << (i + 6);
            var result = JournalGuidance.Next(new InvestigationProgress(mask), records, mechs, foundry, golem, spared, reader);
            if (result != null) keys.Add(result);
            return result;
        }

        const Record noShift = all & ~(Record.Engineer | Record.West | Record.East | Record.Seam |
            Record.Order | Record.Needle | Record.Patch);
        Check(Lead(noShift, 63) == "RingBell" && Lead(noShift, 3, mechs: false) == "Mechs", "bell at 13 and 9");
        const Record noTicket = all & ~(Record.Ticket | Record.Message | Record.Reader | Record.Patch);
        Check(Lead(noTicket & ~Record.Captain, 31) == "Whistle" && Lead(noTicket, 31, "Missing") == "ReplaceBall"
            && Lead(noTicket, 31, "Shimmer") == "Ball", "captain, replacement and Shimmer before ticket");
        const Record noOffice = all & ~(Record.Doll | Record.Patrol | Record.Order | Record.Needle);
        Check(Lead(noOffice, 31) == "Office" && Lead(noOffice | Record.Doll, 15) == "Badge"
            && Lead(noOffice, 31, foundry: false) == "Build", "office, badge and missing foundry");
        const Record survey = all & ~(Record.West | Record.East | Record.Seam | Record.Patch);
        Check(Lead(survey) == "Coasts" && Lead(survey | Record.West) == "East" && Lead(survey | Record.East) == "West"
            && Lead(survey | Record.West | Record.East) == "Probe", "both readings before power");
        Check(Lead(all & ~(Record.Order | Record.Needle)) == "Manifest" && Lead(all & ~Record.Needle) == "GiantNeedle",
            "manifest before needle");
        const Record desk = noTicket | Record.Ticket;
        Check(Lead(desk & ~Record.Archive, 1) == "Shelf" && Lead(desk & ~Record.Watch, 1) == "Latches",
            "archive and window");
        Check(Lead(desk, golem: false) == "Travel1" && Lead(desk) == "Align"
            && Lead(desk & noOffice, 31, foundry: false, golem: false) == "Golem", "Golem gates alignment");
        foreach (string reader in new[] { "NeedNotebook", "RestorePage", "CopyPage" })
            Check(Lead(desk, reader: reader) == reader, "portrait prerequisite " + reader);
        Check(Lead(desk | Record.Message, reader: "LostShelf") == "LostShelf"
            && Lead(desk | Record.Message, reader: "Behind") == "Shaft"
            && Lead(all & ~Record.Patch) == "Focus", "reader before patch, with or without library");
        Check(Lead(all, 1) == "Travel2" && Lead(all, 1, spared: true) == "Travel6"
            && Lead(all, 32, spared: true) == "Travel1" && Lead(all, 3) == null, "reflection only after mercy");

        // All 18-bit counts, even distributions short of two in one category.
        for (int mask = 0; mask < 1 << 18; mask++)
        {
            var clues = new InvestigationProgress(mask);
            string lead = JournalGuidance.Next(clues, all, true, true, true, false, "Archivist");
            Check((lead != null) == (clues.Total is >= 9 and < 14) && lead != "Travel6", "count or slain route");
            if (lead != null) keys.Add(lead);
        }

        foreach (string lang in new[] { "zh-Hans", "en-US" })
        {
            string file = Path.Combine(root, "../../Localization", lang, "Mods.FracturedRefrain.Inquiry.Journal.hjson");
            string[] lines = File.ReadAllLines(file);
            string Text(string key) => lines.Single(line => line.TrimStart().StartsWith(key + ": "))
                .Split(": ", 2)[1].Trim('"');
            foreach (string key in keys)
            {
                string line = string.Format(Text("FollowUp"), Text(key));
                foreach (float ui in new[] { 1f, 1.5f, 2f })
                {
                    int w = Math.Min(600, (int)(800 / ui) - 24) - 28;
                    int h = Math.Min(420, (int)(600 / ui) - 24) - 142;
                    float width = line.Length * (lang == "zh-Hans" ? 18 : 10);
                    var (body, tip) = JournalLayout.Fit(w, h, 660, 330, width, 32);
                    Check(tip > 0 && width * tip <= w - 31.99f && tip * 32 <= 24, "tip within paper");
                    Check(body > 0 && 56 + body * 330 + 10 < h - 21 - tip * 16, "no overlap with story");
                }
            }
        }
        Check(JournalLayout.Fit(572, 278, 440, 220, 0, 0) == (.9f, 0f), "original page without a tip");
    }
}
