using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.Visuals;

public enum SceneVisualPriority
{
    Environment,
    Boss,
    LucidSnapshot
}

/// <summary>只读查询本机场景优先级，不负责激活或关闭任何视觉效果。</summary>
public static class SceneVisualArbitration
{
    private static bool HasLocalScene =>
        Main.netMode != NetmodeID.Server && !Main.gameMenu && Main.LocalPlayer is { active: true };

    public static bool IsLucidSnapshotActive =>
        HasLocalScene && LucidDreamcoreSkySystem.OwnsSky(Main.LocalPlayer);

    public static bool HasActiveBoss
    {
        get
        {
            if (!HasLocalScene)
                return false;

            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] ||
                    npc.type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail)
                    return true;
            }

            return false;
        }
    }

    /// <summary>Sky、Overlay 和 Filter 仍需自行判断所属 Boss 或环境是否生效。</summary>
    public static bool CanShow(SceneVisualPriority priority)
    {
        if (!HasLocalScene)
            return false;

        SceneVisualPriority current = IsLucidSnapshotActive ? SceneVisualPriority.LucidSnapshot
            : HasActiveBoss ? SceneVisualPriority.Boss
            : SceneVisualPriority.Environment;
        return priority == current;
    }
}
