using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.ChatGPT;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.ChatGPT;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiChatGPTPlayer : ModPlayer, ISkyAiPlayerHandler
{
    public SkyAiKind Kind => SkyAiKind.ChatGPT;
    private readonly Stack<(NPC Target, int Life, int Solo, int SessionId)> pendingHits = new();
    private int regenDelay, regenSessionId;
    private int pendingLethalRecoil;
    internal bool ResolvingLethalRecoil { get; private set; }
    private long recoilRemainder;
    private bool syncLife;
    private int soundCooldown;
    internal int FlashAge { get; private set; } = ChatGPTLink.FlashTicks;

    public bool OnBegin(SkyAiSession s)
    {
        pendingHits.Clear();
        ClearRegen();
        recoilRemainder = 0;
        soundCooldown = 0;
        FlashAge = ChatGPTLink.FlashTicks;
        return s.Boss is ChatGPTBoss { SoloScaledLifeMax: > 0 };
    }

    private bool Fighting(int id) => SkyAiEncounterSystem.LocalSession is
        { Kind: SkyAiKind.ChatGPT, Fighting: true } s && s.Id == id &&
        SkyAiEncounterSystem.IsMember(Player.whoAmI, Kind, id);

    private void ClearRegen() => regenSessionId = regenDelay = 0;

    private bool SuppressRegen()
    {
        if (regenDelay > 0 && Fighting(regenSessionId))
            return true;
        ClearRegen();
        return false;
    }

    public override void UpdateLifeRegen()
    {
        if (!SuppressRegen())
            return;
        Player.lifeRegen = Math.Min(0, Player.lifeRegen);
        // Vanilla adds four directly to lifeRegenCount after both hooks for Palladium.
        Player.palladiumRegen = false;
    }

    public override void NaturalLifeRegen(ref float regen)
    {
        // Vanilla computes idle regeneration AFTER UpdateLifeRegen.
        if (SuppressRegen())
        {
            regen = Math.Min(0f, regen);
            regenDelay--;
        }
    }

    public override void UpdateDead() => ClearRegen();

    public override void OnEnterWorld()
    {
        ClearRegen();
        pendingHits.Clear();
        pendingLethalRecoil = 0;
        syncLife = false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer ||
            target.ModNPC is not ChatGPTBoss boss || boss.SoloScaledLifeMax <= 0 ||
            boss.Session != SkyAiEncounterSystem.LocalSession || !boss.Allows(Player.whoAmI))
            return;
        // A projectile's own OnHit can trigger another strike before PlayerLoader.OnHitNPC.
        pendingHits.Push((target, target.life, boss.SoloScaledLifeMax, boss.Session.Id));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        // A lethal strike can finish the encounter before this hook runs in single player.
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer ||
            !pendingHits.TryPeek(out var before) || before.Target != target)
            return;
        pendingHits.Pop();
        int effectiveDamage = Math.Min(damageDone, before.Life);
        if (Player.dead || pendingLethalRecoil > 0 || effectiveDamage <= 0)
            return;

        if (Fighting(before.SessionId))
        {
            regenSessionId = before.SessionId;
            regenDelay = 120;
        }
        int solo = before.Solo;
        // Keep fractional HP in units of 1/solo, including across rapid one-damage hits.
        recoilRemainder += 3L * effectiveDamage * Player.statLifeMax2;
        int deduct = (int)Math.Min(recoilRemainder / solo, int.MaxValue);
        recoilRemainder %= solo;
        if (deduct <= 0)
            return;
        Player.statLife -= deduct;
        CombatText.NewText(Player.Hitbox, new Color(255, 48, 72), $"-{deduct}", dramatic: true);
        ChatGPTLink.Pulse(Player, soundCooldown == 0);
        if (soundCooldown == 0)
            soundCooldown = 6;
        FlashAge = 0;
        if (Player.statLife <= 0)
        {
            syncLife = false;
            // Melee sends DamageNPC after OnHitNPC. Dying here invalidates the final strike.
            Player.statLife = 1;
            pendingLethalRecoil = deduct;
            return;
        }
        syncLife = Main.netMode == NetmodeID.MultiplayerClient;
    }

    internal void FlushRecoil()
    {
        pendingHits.Clear();
        if (soundCooldown > 0)
            soundCooldown--;
        if (FlashAge < ChatGPTLink.FlashTicks)
            FlashAge++;
        // Flush even if the encounter ended or the player healed after the lethal hit.
        int lethalDamage = pendingLethalRecoil;
        pendingLethalRecoil = 0;
        if (lethalDamage > 0 && !Player.dead)
        {
            ClearRegen();
            Player.statLife = 0;
            // The final hit can end the session before this local death reaches PreKill.
            ResolvingLethalRecoil = true;
            try
            {
                Player.KillMe(PlayerDeathReason.ByCustomReason(
                    NetworkText.FromKey("Mods.FracturedRefrain.Common.SkyAi.Death.ChatGPT", Player.name)), lethalDamage, 0);
            }
            finally
            {
                ResolvingLethalRecoil = false;
            }
            if (!Player.dead)
            {
                Player.statLife = Math.Max(1, Player.statLife);
                SkyAiEncounterSystem.AbortLocal();
            }
        }
        if (syncLife && !Player.dead && Player.statLife > 0 && Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
        syncLife = false;
    }

    public void OnEvent(SkyAiSession s, byte op, int a, int b) { }
    public void OnEnd(SkyAiSession s, bool victory)
    {
        ClearRegen();
        FlashAge = ChatGPTLink.FlashTicks;
    }

    public void OnForceAbort(SkyAiSession s) => OnEnd(s, false);
}
