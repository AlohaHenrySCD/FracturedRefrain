using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Neon;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.Neon;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiNeonPlayer : ModPlayer, ISkyAiPlayerHandler
{
    public SkyAiKind Kind => SkyAiKind.Neon;

    public bool OnPrepare(SkyAiSession session) => NeonHitDetection.Ready && NeonHudSystem.CanEnter(Player);
    public bool OnBegin(SkyAiSession session) => NeonHudSystem.Begin(Player, session);
    public void OnEvent(SkyAiSession session, byte op, int a, int b) { }

    public void OnEnd(SkyAiSession session, bool victory)
    {
        ((NeonBoss)session.Boss).ResetDodge();
        NeonHudSystem.End(session);
    }

    public void OnForceAbort(SkyAiSession session) => OnEnd(session, false);

    public override void SetControls()
    {
        if (Player.whoAmI != Main.myPlayer || !NeonHudSystem.Maintain())
            return;
        Player.controlCreativeMenu = false;
        if (!NeonHudSystem.InMenu)
            Player.controlInv = false;
    }
}
