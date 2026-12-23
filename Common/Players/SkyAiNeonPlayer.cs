using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Neon;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.Neon;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiNeonPlayer : ModPlayer, ISkyAiPlayerHandler
{
    public SkyAiKind Kind => SkyAiKind.Neon;

    public bool OnPrepare(SkyAiSession session) => NeonHitDetection.Ready && SkyAiWorldSystem.Admitted(Player, Kind);
    public bool OnBegin(SkyAiSession session) => NeonHitDetection.Ready && SkyAiWorldSystem.Admitted(Player, Kind);
    public void OnEvent(SkyAiSession session, byte op, int a, int b) { }
    public void OnEnd(SkyAiSession session, bool victory) => ((NeonBoss)session.Boss).ResetDodge();
    public void OnForceAbort(SkyAiSession session) => OnEnd(session, false);
}
