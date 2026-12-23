using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

internal sealed class HarborSpawn : ModSystem
{
    internal static bool InCity(Point tile)
    {
        if (!HarborMap.Active)
            return false;
        if (tile.Y < HarborMap.Ceiling)
            return HarborCity.RoomAt(tile.X, tile.Y) >= 0 || HarborArcade.Protected(tile);

        int east = HarborSystem.CompactQuay ? HarborMap.PierEnd : HarborMap.Right;
        return tile.X >= HarborMap.Left && tile.X <= east && tile.Y < HarborMap.Sea;
    }

    public override void Load() => On_NPC.SpawnNPC += NaturalSpawns;
    public override void Unload() => On_NPC.SpawnNPC -= NaturalSpawns;

    // Vanilla rolls enemies and critters from the same pool entry, and can
    // change variants with SetDefaults after OnSpawn. Check the finished roll
    // before the first NPC update, leaving existing NPCs and scripted spawns alone.
    internal static void NaturalSpawns(On_NPC.orig_SpawnNPC spawn)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !HarborMap.Active)
        {
            spawn();
            return;
        }

        Span<bool> occupied = stackalloc bool[Main.maxNPCs];
        for (int i = 0; i < occupied.Length; i++)
            occupied[i] = Main.npc[i].active;
        spawn();
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (occupied[npc.whoAmI] || npc.friendly || npc.townNPC || npc.CountsAsACritter ||
                NPCID.Sets.CountsAsCritter[npc.type])
                continue;
            if (InCity(npc.Bottom.ToTileCoordinates()))
                HarborResidentSystem.Remove(npc);
        }
    }
}
