using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class FerStoryPlayer : ModPlayer
{
    private int previousBosses;
    private uint lastDefeat;
    private string recentPool;

    public override void OnEnterWorld()
    {
        previousBosses = Bosses();
        recentPool = null;
    }

    // Watch synced first kills, including bosses outside this client's NPC range.
    private static int Bosses() =>
        (NPC.downedSlimeKing ? 1 : 0) | (NPC.downedBoss1 ? 2 : 0) | (NPC.downedBoss2 ? 4 : 0) |
        (NPC.downedQueenBee ? 8 : 0) | (NPC.downedBoss3 ? 16 : 0) | (Main.hardMode ? 32 : 0) |
        (NPC.downedMechBoss1 ? 64 : 0) | (NPC.downedMechBoss2 ? 128 : 0) | (NPC.downedMechBoss3 ? 256 : 0) |
        (NPC.downedQueenSlime ? 512 : 0) | (NPC.downedEmpressOfLight ? 1024 : 0) |
        (NPC.downedPlantBoss ? 2048 : 0) | (NPC.downedGolemBoss ? 4096 : 0);

    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            return;
        int current = Bosses();
        int added = current & ~previousBosses;
        previousBosses = current;
        if (added == 0)
            return;

        lastDefeat = Main.GameUpdateCount;
        recentPool = added switch
        {
            >= 2048 => "PostPlantGolem",
            >= 1024 => "PostEmpressOfLight",
            >= 512 => "PostQueenSlime",
            >= 64 => "PostMechBoss",
            >= 32 => "PostWallOfFlesh",
            >= 16 => "PostSkeletron",
            >= 8 => "PostQueenBee",
            >= 4 => "PostEvilBoss",
            _ => "PostEarlyBoss"
        };
    }

    internal string RecentPool => Main.GameUpdateCount - lastDefeat < 60 * 180 ? recentPool : null;
}
