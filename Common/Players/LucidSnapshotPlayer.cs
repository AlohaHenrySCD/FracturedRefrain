using System;
using FracturedRefrain.Common.SeaStation;
using FracturedRefrain.Common.Systems.SkyAi;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class LucidSnapshotPlayer : ModPlayer
{
    internal bool WearingPhoto;
    internal bool ShowCompanion;

    public override void ResetEffects() => WearingPhoto = ShowCompanion = false;

    public static bool HasLucidCaseEquipped(Player player) =>
        player is { active: true, dead: false, ghost: false } &&
        player.GetModPlayer<LucidSnapshotPlayer>().WearingPhoto;

    public override void PostUpdateEquips()
    {
        if (!WearingPhoto || SeaVisit.Inside) return;
        Player.noFallDmg = true;
        Player.wingTimeMax = Math.Max(2, (int)(Player.wingTimeMax * 1.4f));
        Player.wingTime = Player.wingTimeMax;
    }

    public override void PreUpdateMovement()
    {
        if (Player.whoAmI != Main.myPlayer || !WearingPhoto || SeaVisit.Inside ||
            Player.dead || Player.ghost || Player.CCed || Player.mount.Active ||
            Player.pulley || Player.grappling[0] >= 0)
            return;

        if (Player.controlJump && Player.wingsLogic == 0)
            Player.velocity.Y = -10f * Player.gravDir;
        else if (Player.controlUp && !Player.controlJump && !Player.controlDown)
            Player.velocity.Y = 0f;
    }

    // Rewind still needs to respect the scripted life bar in DeepSeek.
    internal bool ScriptedLife
    {
        get
        {
            if (Main.netMode != NetmodeID.MultiplayerClient &&
                SkyAiEncounterSystem.TryGetSession(Player, out SkyAiSession session) &&
                session.Kind == SkyAiKind.DeepSeek)
                return true;

            return Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer &&
                Player.GetModPlayer<SkyAiDeepSeekPlayer>().Active;
        }
    }
}
