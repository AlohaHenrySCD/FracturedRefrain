using System;
using System.IO;
using FracturedRefrain.Common.Net;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

[Flags]
internal enum ForestBeat : byte
{
    Ferry = 1,
    Stag = 2,
    StagSaved = 4,
    Crown = 8,
    Garden = 16,
    Vigil = 32,
    Departed = 64
}

// The way out must also be clear after taking the direct route to the masked man.
// Only actual choices, such as freeing the stag, are remembered as made.
internal static class ForestJourney
{
    private const ForestBeat Paths = ForestBeat.Ferry | ForestBeat.Stag;
    internal const ForestBeat Terrain = Paths | ForestBeat.Crown;
    internal static ForestBeat Progress;
    internal static bool Reached(ForestBeat beat) =>
        ((Progress | (ForestWorld.Resolved ? Paths : 0)) & beat) == beat;

    internal static bool InChamber(Player player) =>
        player.WithinRange(ForestMap.Feet(ForestMap.Mask, ForestMap.Floor - 2), 420) ||
        player.WithinRange(ForestMap.Feet(ForestMap.Root, ForestMap.Floor - 2), 320);

    internal static string Hint(Player player)
    {
        static string Line(string key) => Language.GetTextValue(ForestWorld.Key + key);
        if (ForestWorld.Fighting)
            return Line("Rise");
        if (ForestWorld.Resolved && player.Center.X < 172 * 16)
            return ForestPlayhouse.Line(ForestVigil.Finished ? "Record" : "Drums");
        if (ForestWorld.Resolved && !ForestVigil.Finished &&
            player.WithinRange(ForestMap.Feet(ForestVigil.Landing), 620))
            return ForestVigil.Line("Help");
        if (ForestWorld.Slain && !Reached(ForestBeat.Crown) && player.Center.Y < (ForestMap.Floor - 28) * 16 &&
            player.Center.X / 16f is >= 564 and <= 895)
            return ForestCrown.Hint;
        if (ForestWorld.Slain)
            return Line(ForestToken.Carries<SeerPass>(player) ? "ReturnPort" : "FindSeer");
        if (ForestWorld.Rescued)
        {
            if (!ForestToken.Carries<EmeraldLeaf>(player))
                return Line("FindMask");
            if (Reached(ForestBeat.Vigil))
                return Line("Farewell");
            if (player.Center.X >= ForestMap.West * 16)
                return Line("WestRoad");
            return ForestVigil.Line("Where");
        }
        if (player.Center.X >= ForestMap.East * 16)
            return Line("Dive");
        if (!Reached(ForestBeat.Ferry))
            return ForestFerry.Hint;
        if (!Reached(ForestBeat.Stag))
            return Language.GetTextValue(ForestStag.Key + (ForestStag.Current?.Hint ?? "Wake"));
        if (ForestStory.RootVisible)
        {
            if (InChamber(player))
                return Line(ForestStory.CanBorrowAxe(player) ? "NeedAxe" : "LastCut");
            return Line(player.Center.X < ForestMap.Root * 16 ? "BackEast" : "DryPath");
        }
        if (ForestWorld.Cursed && !ForestWorld.Marked(player))
            return Line("WaitForParty");
        if (player.Center.Y > (ForestMap.Canopy + 65) * 16 && player.Center.X > (ForestMap.Hollow + 25) * 16)
            return Line("Fork");
        return ForestCrown.Hint;
    }

    internal static void Finish(ForestBeat beat)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ForestStory.Exploring || Reached(beat))
            return;
        Progress |= beat;
        if ((beat & Terrain) != 0)
            ForestLandscape.ApplyState();
        ForestWorld.Sync();
    }

    internal static void Interact(byte action)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            Act(Main.LocalPlayer, action);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = ModContent.GetInstance<ForestWorld>().Mod.GetPacket();
            packet.Write((byte)PacketType.ForestJourney);
            packet.Write(action);
            packet.Send();
        }
    }

    internal static void Receive(BinaryReader reader, int sender, int size)
    {
        if (Main.netMode == NetmodeID.Server && size == 2 && (uint)sender < Main.maxPlayers)
            Act(Main.player[sender], reader.ReadByte());
    }

    private static void Act(Player player, byte action)
    {
        if (!ForestStory.Exploring || !ForestWorld.Online(player) || player.CCed || player.noItems)
            return;
        if (action < 4)
            ForestFerry.Choose(player, action);
        else if (action is >= 40 and < 43)
            ForestStag.Act(player, action);
        else if (action is >= 80 and < 88)
            ForestCrown.Act(player, action);
        else if (action is >= 100 and <= 103)
            ForestGarden.Act(player, action);
        else if (action is >= 120 and <= 124)
            ForestVigil.Act(player, action);
    }
}
