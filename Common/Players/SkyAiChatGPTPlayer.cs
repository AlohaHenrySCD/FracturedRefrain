using System;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.ChatGPT;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiChatGPTPlayer : ModPlayer, ISkyAiPlayerHandler
{
    public SkyAiKind Kind => SkyAiKind.ChatGPT;
    private SkyAiSession link;
    private long damage;
    private int elapsed;

    internal int LinkAge(SkyAiSession s) => link == s ? elapsed : -1;

    public bool OnBegin(SkyAiSession s)
    {
        ResetLink();
        return true;
    }

    public void OnEvent(SkyAiSession s, byte op, int a, int b)
    {
        // The encounter handler validates the segment and deduplicates retransmissions.
        if (op != 3 || b != ChatGPTLink.Duration || link != null || Player.whoAmI != Main.myPlayer ||
            SkyAiEncounterSystem.LocalSession != s)
            return;
        link = s;
        damage = (3L * Player.statLifeMax2 + 2) / 4;
        elapsed = 0;
    }

    public override void PostUpdate()
    {
        if (link == null || Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            return;
        if (link != SkyAiEncounterSystem.LocalSession)
        {
            ResetLink();
            return;
        }
        if (!link.Valid || !link.Fighting ||
            !SkyAiEncounterSystem.IsMember(Player.whoAmI, Kind, link.Id) || Player.creativeGodMode)
        {
            SkyAiEncounterSystem.AbortLocal();
            return;
        }

        // Advance exactly one local update, independent of boss clock corrections or equipment changes.
        const int duration = ChatGPTLink.Duration;
        int n = ++elapsed;
        int debit = (int)(damage * n / duration - damage * (n - 1) / duration);
        Player.statLife -= debit;
        if (Player.statLife <= 0)
        {
            Player.statLife = 0;
            Player.KillMe(PlayerDeathReason.ByCustomReason(
                NetworkText.FromKey("Mods.FracturedRefrain.Common.SkyAi.Death.ChatGPT", Player.name)), debit, 0);
            // Another mod can veto PreKill. Leave immediately without a successful receipt.
            if (!Player.dead)
                Player.statLife = Math.Max(1, Player.statLife);
            SkyAiEncounterSystem.AbortLocal();
            return;
        }

        ChatGPTLink.Pulse(Player, n);
        if (n == duration)
        {
            SkyAiSession paid = link;
            ResetLink();
            SkyAiEncounterSystem.CompleteLink(paid);
        }
    }

    public void OnEnd(SkyAiSession s, bool victory) => ResetLink();
    public void OnForceAbort(SkyAiSession s) => ResetLink();

    private void ResetLink()
    {
        link = null;
        elapsed = 0;
        damage = 0;
    }
}
