using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.CursedForest;

// The tile style, anchor index and action offset all identify the same control.
internal enum Knot : byte { Bellows, Winch, Amber, Jade, Left, Middle, Right, Wheel }

public sealed partial class ForestCrown : ModSystem
{
    internal const byte FirstAction = 80;
    internal static readonly Point[] Sites = [
        new(586, 414), new(604, 320), new(637, 344), new(710, 280),
        new(681, 310), new(688, 310), new(695, 310), new(809, 240)
    ];

    [Flags]
    private enum Work : byte { Wind = 1, Line = 2, Amber = 4, Jade = 8, Both = Amber | Jade, Bridge = 16 }
    private static Work progress;

    // Base three, from the left. The hanging pattern is sun, leaf, moon.
    private const byte Pattern = 0 + 1 * 3 + 2 * 9;
    private const byte Start = 2 + 2 * 3 + 2 * 9;
    private static byte thread = Start;

    // Ending the curse opens the roads and spring. It doesn't mend the windmill.
    internal static bool Finished => ForestJourney.Reached(ForestBeat.Crown);
    internal static bool Open => Finished || ForestWorld.Resolved;
    private static bool Has(Work piece) => Finished || (progress & piece) == piece;
    internal static bool Blowing => Has(Work.Wind);
    internal static bool Lowered => Has(Work.Line);
    internal static bool Woven => Has(Work.Bridge);

    public override void ClearWorld()
    {
        progress = 0;
        thread = Start;
        ResetEffects();
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // SWL may already point at the destination. Only the unfinished repair
        // needs its own save data. Completed work lives in the journey flags.
        if (!ForestWorld.Resolved || Finished || progress == 0)
            return;
        tag["Work"] = (byte)progress;
        tag["Thread"] = thread;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        // ForestWorld may load after this system. A missing record means a fresh loom.
        if (!ForestWorld.Active || !tag.ContainsKey("Work"))
            return;
        progress = (Work)tag.GetByte("Work") & (Work.Wind | Work.Line | Work.Both | Work.Bridge);
        thread = tag.ContainsKey("Thread") ? tag.GetByte("Thread") : Start;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write((byte)progress);
        writer.Write(thread);
    }

    public override void NetReceive(BinaryReader reader)
    {
        Work before = progress;
        progress = (Work)reader.ReadByte();
        thread = reader.ReadByte();
        if (ForestWorld.Active && before != progress)
            ForestLandscape.ApplyCrown();
    }

    internal static string Text(string key) => Language.GetTextValue("Mods.FracturedRefrain.ForestCrown." + key);

    internal static string Hint
    {
        get
        {
            if (Finished)
                return Text(ForestWorld.Resolved ? "ToLetter" : "ToSpring");
            if (!Blowing)
                return Text(ForestWorld.Resolved ? "Mend" : "ToWind");
            if (!Lowered)
                return Text("ToLine");
            if (!Has(Work.Amber))
                return Text(Has(Work.Jade) ? "ToAmber" : "ToShuttles");
            return Text(!Has(Work.Jade) ? "ToJade" : !Woven ? "ToLoom" : "ToWheel");
        }
    }

    private static int Digit(Knot dial)
    {
        int place = dial == Knot.Left ? 1 : dial == Knot.Middle ? 3 : 9;
        return (Woven ? Pattern : thread) / place % 3;
    }

    internal static int Frame(Knot knot) => knot switch
    {
        Knot.Bellows => Blowing ? 1 : 0,
        Knot.Winch => Lowered ? 1 : 0,
        Knot.Amber => Has(Work.Amber) ? 1 : 0,
        Knot.Jade => Has(Work.Jade) ? 1 : 0,
        Knot.Wheel => Finished ? 1 : 0,
        _ => Digit(knot)
    };

    internal static bool Available(Knot knot) => ForestJourney.Reached(ForestBeat.Stag) && !Finished && knot switch
    {
        Knot.Bellows => !Blowing,
        Knot.Winch => Blowing && !Lowered,
        Knot.Amber or Knot.Jade => Lowered && Frame(knot) == 0,
        Knot.Wheel => Woven,
        _ => Has(Work.Both) && !Woven
    };

    internal static Vector2 Center(Knot knot) => Sites[(int)knot].ToVector2() * 16 + new Vector2(8, -40);

    // ForestJourney has already checked the direction, player and exploration state.
    internal static void Act(Player player, byte action)
    {
        int index = action - FirstAction;
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)index >= Sites.Length)
            return;

        Knot knot = (Knot)index;
        if (!Available(knot) || !player.WithinRange(Center(knot), 146) ||
            !ForestWorld.Resolved && knot != Knot.Bellows && !player.GetModPlayer<ForestPlayer>().ReachedCanopy)
            return;
        Point site = Sites[index];
        Tile tile = Main.tile[site.X, site.Y - 3];
        if (!tile.HasUnactuatedTile || tile.TileType != ModContent.TileType<WindKnot>() || WindKnot.Style(tile) != knot)
            return;

        Work before = progress;
        switch (knot)
        {
            case Knot.Bellows: progress |= Work.Wind; break;
            case Knot.Winch: progress |= Work.Line; break;
            case Knot.Amber: progress |= Work.Amber; break;
            case Knot.Jade: progress |= Work.Jade; break;
            case Knot.Wheel:
                ForestJourney.Finish(ForestBeat.Crown);
                return;
            default:
                // Each handle carries its own thread and the adjacent threads one notch.
                int left = (Digit(Knot.Left) + (knot == Knot.Right ? 0 : 1)) % 3;
                int middle = (Digit(Knot.Middle) + 1) % 3;
                int right = (Digit(Knot.Right) + (knot == Knot.Left ? 0 : 1)) % 3;
                thread = (byte)(left + middle * 3 + right * 9);
                if (thread == Pattern)
                    progress |= Work.Bridge;
                break;
        }
        if (before != progress)
            ForestLandscape.ApplyCrown();
        ForestWorld.Sync();
    }

    // The weaver left an example by the loom. Work backwards from the two edges
    // so the note can suggest one move from any position, including co-op turns.
    internal static string ReadNote()
    {
        if (Finished)
            return Text("Before") + "\n" + Text("LetterTitle") + "\n" + Text("Letter");
        if (!Has(Work.Both) || Woven)
            return Text(Woven ? "After" : "Before") + "\n" + Hint;

        int left = 3 - Digit(Knot.Left), middle = 4 - Digit(Knot.Middle), right = 5 - Digit(Knot.Right);
        // L + M = left, L + M + R = middle, M + R = right (mod 3).
        string move = (middle - right) % 3 != 0 ? "HelpLeft" :
            (middle - left) % 3 != 0 ? "HelpRight" : "HelpMiddle";
        return Text("Rule") + "\n" + Text(move);
    }
}
