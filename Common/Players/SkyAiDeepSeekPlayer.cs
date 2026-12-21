using System;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.DeepSeek;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class SkyAiDeepSeekPlayer : ModPlayer, ISkyAiPlayerHandler
{
    public SkyAiKind Kind => SkyAiKind.DeepSeek;
    internal static SkyAiDeepSeekPlayer Current { get; private set; }
    private SkyAiSession session;
    private int lastCollision, pendingPeak;
    private readonly object lifeLock = new();
    private int safeSavedLife;
    // PreSavePlayer, Serialize and PostSavePlayer run synchronously on each save's own thread.
    [ThreadStatic] private static (SkyAiDeepSeekPlayer Owner, int Life) saving;
    private bool rebuildingStats, overflow, committing, syncPending;
    private bool Local => Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer && Player == Main.LocalPlayer;
    internal bool Active => Current == this && Local && !Player.dead && !Player.ghost;

    public bool OnPrepare(SkyAiSession s) => Local && Player.active && !Player.dead && !Player.ghost &&
        !Player.creativeGodMode && Player.statLife > 0 && Player.statLifeMax2 > 1 &&
        DeepSeekLifeSystem.Ready && s.Kind == Kind && s.Valid && s.Contains(Player.whoAmI) && Current == null;

    public bool OnBegin(SkyAiSession s)
    {
        if (Active && session == s)
            return true;
        if (!OnPrepare(s))
            return false;

        session = s;
        lock (lifeLock)
        {
            safeSavedLife = Player.statLife;
            Player.statLife = 1;
        }
        Current = this;
        SyncLife();
        return true;
    }

    public void OnEvent(SkyAiSession s, byte op, int a, int b)
    {
        if (op != 2 || s != session || !Active || committing || overflow || b <= lastCollision || a is < 0 or > 2)
            return;
        lastCollision = b;
        int before = Player.statLife;
        Player.Heal(a switch { 0 => 54, 1 => 82, _ => 108 });
        Sample();
        if (Player.statLife <= before)
            return;
        syncPending = true;
        for (int i = 0; i < 10; i++)
        {
            Vector2 v = (MathHelper.TwoPi * i / 10).ToRotationVector2();
            Dust.NewDustPerfect(Player.Center + v * 12, DustID.Water, v * 2 - Vector2.UnitY,
                60, new Color(99, 242, 164), 1.4f).noGravity = true;
        }
    }

    // Between ResetEffects and accessory updates the displayed maximum is temporarily the base maximum.
    public override void ResetEffects()
    {
        if (Active)
            rebuildingStats = true;
    }

    public override void PostUpdateMiscEffects()
    {
        if (!Active)
            return;
        rebuildingStats = false;
        Sample();
    }

    internal void ObserveHeal()
    {
        if (!Active || committing)
            return;
        syncPending = true;
        CheckUpperBound();
    }

    private void CheckUpperBound()
    {
        if (rebuildingStats)
            pendingPeak = Math.Max(pendingPeak, Player.statLife);
        else if (Player.statLife >= Player.statLifeMax2)
            overflow = true;
    }

    public override void PostNurseHeal(NPC nurse, int health, bool removeDebuffs, int price) => ObserveHeal();

    private void Sample()
    {
        if (!Active || committing)
            return;
        if (Player.statLife < 1)
        {
            Player.statLife = 1;
            syncPending = true;
        }
        CheckUpperBound();
        if (!rebuildingStats && pendingPeak > 0)
        {
            overflow |= pendingPeak >= Player.statLifeMax2;
            pendingPeak = 0;
        }
    }

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust,
        ref PlayerDeathReason damageSource)
    {
        if (!Active || committing || Player.statLife > 0)
            return true;
        Player.statLife = 1;
        syncPending = true;
        return false;
    }

    public override void PostUpdate()
    {
        if (Current == this)
            UpdateLife();
    }

    internal void UpdateLife(bool flush = false)
    {
        if (committing)
            return;
        if (!Active)
        {
            Clear(restore: !Player.dead && !Player.ghost);
            return;
        }
        Sample();
        if (overflow)
        {
            CommitDeath();
            return;
        }
        if (!DeepSeekLifeSystem.Ready || Player.creativeGodMode || session != SkyAiEncounterSystem.LocalSession ||
            !SkyAiEncounterSystem.IsMember(Player.whoAmI, Kind, session.Id))
        {
            LeaveWorld();
            return;
        }
        if (flush && syncPending)
            SyncLife();
    }

    private void CommitDeath()
    {
        SkyAiSession bound = session;
        committing = true;
        Player.statLife = 0;
        try
        {
            Player.KillMe(PlayerDeathReason.ByCustomReason(NetworkText.FromKey(
                "Mods.FracturedRefrain.Common.SkyAi.Death.DeepSeek", Player.name)), Player.statLifeMax2, 0);
        }
        finally
        {
            // Kill clears combat state on success. A veto must neither retry nor refund H0.
            if (!Player.dead)
            {
                Player.statLife = 1;
                SyncLife();
            }
            Clear();
            if (SkyAiEncounterSystem.LocalSession == bound)
                SkyAiEncounterSystem.AbortLocal();
        }
    }

    public void OnEnd(SkyAiSession s, bool victory) => End(s);
    public void OnForceAbort(SkyAiSession s) => End(s);

    private void End(SkyAiSession s)
    {
        if (s != session || committing)
            return;
        if (Active)
        {
            Sample();
            // op 4 can arrive inside GetData. Defer KillMe to an update or world teardown.
            if (overflow)
                return;
        }
        Clear(restore: !Player.dead && !Player.ghost);
        if (Local && !Player.dead && !Player.ghost)
            SyncLife();
    }

    internal void LeaveWorld()
    {
        if (Current != this || committing)
            return;
        if (SkyAiEncounterSystem.LocalSession == session)
            SkyAiEncounterSystem.AbortLocal();
        if (Current == this)
            End(session);
        if (Active && overflow)
            CommitDeath();
    }

    private int RestoredLife => Math.Clamp(safeSavedLife, 1, Math.Max(1, Player.statLifeMax2));

    public override void PreSavePlayer()
    {
        lock (lifeLock)
            saving = safeSavedLife > 0 ? (this, RestoredLife) : default;
    }

    public override void PostSavePlayer() => saving = default;

    internal static int ReadSafeLifeForSerialize(Player player)
    {
        if (!player.TryGetModPlayer(out SkyAiDeepSeekPlayer state))
            return player.statLife;
        lock (state.lifeLock)
        {
            if (saving.Owner == state)
                return saving.Life;
            return state.safeSavedLife > 0 ? state.RestoredLife : player.statLife;
        }
    }

    private void SyncLife()
    {
        syncPending = false;
        if (Main.netMode == NetmodeID.MultiplayerClient && Local && !Player.dead && Player.statLife > 0)
            NetMessage.SendData(MessageID.PlayerLifeMana, number: Player.whoAmI);
    }

    public override void PlayerDisconnect() => LeaveWorld();
    public override void OnEnterWorld() => LeaveWorld();
    public override void OnRespawn() => Clear();
    public override void UpdateDead() => Clear();
    public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource) => Clear();

    private void Clear(bool restore = false)
    {
        // Retire the combat value only after restoring live HP. An in-flight save owns its snapshot.
        lock (lifeLock)
        {
            if (restore && safeSavedLife > 0)
                Player.statLife = RestoredLife;
            safeSavedLife = 0;
        }
        if (Current == this)
            Current = null;
        session = null;
        lastCollision = pendingPeak = 0;
        rebuildingStats = overflow = committing = syncPending = false;
    }
}
