using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

// The smallest annex fits entirely on screen and some bays have safe walls.
// Search for a free floor inside the factory instead of enlarging the world's normal spawn pool.
public sealed class FoundryPopulation : ModSystem
{
    internal static bool Inside(Player p)
    {
        if (!p.active || p.dead || p.ghost || !FoundryWorld.Bounds.Contains(p.Center.ToTileCoordinates()))
            return false;
        if (!Workshop.Restored) return true;
        Vector2 scrap = FoundryWorld.Node(StationKind.Scrap).ToWorldCoordinates();
        return p.Center.Y >= scrap.Y - 6 * 16 && p.WithinRange(scrap, 18 * 16);
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Main.hardMode || FoundryWorld.Bounds.IsEmpty ||
            !ShatteredFirmamentSystem.InMainWorld || FurnaceTrial.Active || Main.GameUpdateCount % 300 != 0 ||
            FurnaceTrial.Conflict()) return;
        Player focus = null;
        int players = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Inside(p)) continue;
            if (Main.rand.Next(++players) == 0) focus = p;
        }
        if (focus == null || (focus.calmed && Main.rand.NextBool()) || (Workshop.Restored && Main.rand.NextBool())) return;
        int limit = Workshop.Restored ? 2 : players == 1 ? 4 : 6;
        if (Count() >= limit) return;

        int type = Main.rand.Next(13) switch
        {
            0 or 1 => ModContent.NPCType<RunawayPress>(),
            2 or 3 => ModContent.NPCType<IronPorter>(),
            4 or 5 => ModContent.NPCType<SlagSlime>(),
            6 or 7 => ModContent.NPCType<IronDemon>(),
            8 or 9 => ModContent.NPCType<ScrapReclaimer>(),
            10 when !NPC.AnyNPCs(ModContent.NPCType<FoundryForeman>()) => ModContent.NPCType<FoundryForeman>(),
            _ => ModContent.NPCType<FurnaceWorker>()
        };
        Spawn(focus, type, null);
    }

    internal static int Count()
    {
        int count = 0;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is FactoryEnemy) ++count;
        return count;
    }

    internal static void Spawn(Player target, int type, NPC caller)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Inside(target)) return;
        Rectangle bounds = FoundryWorld.Bounds;
        Point origin = target.Center.ToTileCoordinates();
        for (int attempt = 0; attempt < 32; attempt++)
        {
            int x = origin.X + Main.rand.Next(15, Workshop.Restored ? 23 : 38) * (Main.rand.NextBool() ? 1 : -1);
            if (x < bounds.Left + 2 || x >= bounds.Right - 2) continue;
            for (int y = origin.Y - 2; y <= origin.Y + 28 && y < bounds.Bottom; y++)
            {
                if (y < bounds.Top + 4 || !WorldGen.SolidTile(x, y)) continue;
                Vector2 floor = new(x * 16 + 8, y * 16);
                Vector2 center = floor - Vector2.UnitY * 22;
                if (Collision.SolidCollision(floor - new Vector2(22, 46), 44, 46) ||
                    !Collision.CanHitLine(center, 1, 1, target.Center, 1, 1) || Occupied(center)) break;
                IEntitySource source = caller?.GetSource_FromAI() ?? new EntitySource_SpawnNPC();
                int slot = NPC.NewNPC(source, (int)floor.X, (int)floor.Y, type, ai3: caller == null ? 0 : 1,
                    Target: target.whoAmI);
                if (slot < Main.maxNPCs) Main.npc[slot].netUpdate = true;
                return;
            }
        }
    }

    private static bool Occupied(Vector2 center)
    {
        foreach (Player p in Main.ActivePlayers)
            if (p.WithinRange(center, 200)) return true;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.WithinRange(center, 52)) return true;
        return false;
    }
}
