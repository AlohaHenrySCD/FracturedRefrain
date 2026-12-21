using System;
using System.Collections.Generic;
using FracturedRefrain.Content.NPCs.Library;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Common.NPCs;

public sealed class GrandLibraryGlobalNPC : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        Point center = player.Center.ToTileCoordinates();
        if (SurfaceBounds.Contains(center))
            maxSpawns = 0;
        else if (InVault(center))
        {
            spawnRate = Math.Max(1, spawnRate * 2 / 3);
            maxSpawns += 3;
        }
    }

    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        Point tile = new(spawnInfo.SpawnTileX, spawnInfo.SpawnTileY);
        if (SurfaceBounds.Contains(tile))
        {
            pool.Clear();
            return;
        }
        if (!InVault(tile))
        {
            pool.Remove(ModContent.NPCType<BookWormNPC>());
            pool.Remove(ModContent.NPCType<OrigamiDragonNPC>());
            pool.Remove(ModContent.NPCType<OrigamiWraithNPC>());
            pool.Remove(ModContent.NPCType<WiseMirrorNPC>());
            pool.Remove(ModContent.NPCType<ChompingTomeNPC>());
            pool.Remove(ModContent.NPCType<CrumpledDraft404NPC>());
            return;
        }

        pool.Clear();
        // Require the player to actually be inside the vault, and SpawnTileY is the support tile.
        if (!Main.hardMode || !InVault(spawnInfo.Player.Center.ToTileCoordinates()) || !InVault(new Point(tile.X, tile.Y - 1)))
            return;
        pool[ModContent.NPCType<BookWormNPC>()] = 1f;
        pool[ModContent.NPCType<OrigamiDragonNPC>()] = 1f;
        pool[ModContent.NPCType<OrigamiWraithNPC>()] = 0.75f;
        pool[ModContent.NPCType<WiseMirrorNPC>()] = 0.6f;
        pool[ModContent.NPCType<CrumpledDraft404NPC>()] = NPC.downedGolemBoss ? 0.035f : 0.006f;
        if (NPC.downedGolemBoss)
            pool[ModContent.NPCType<ChompingTomeNPC>()] = 0.55f;
    }
}
