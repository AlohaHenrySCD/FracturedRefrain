using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed partial class LucidSnapshotPlayer
{
    internal int RetakeTimer { get; private set; }
    internal int RetakeCooldown { get; private set; }
    internal int ShutterHoldTicks { get; private set; }
    internal int PageTimer { get; private set; }
    internal int CapturedCount { get; private set; }

    private const int ChargeDuration = 45;
    private const int CaptureLimit = 32;
    private int _captureTimeout;
    private int _lethalWindow;
    private Vector2 _throwVelocity;
    private int _pageCharge;
    private bool _pageRequested;
    private List<(NPC Body, int Slot, int Type)> _pageTargets;

    private void ApplyDreamPassives()
    {
        Player.noKnockback = true;
        Player.noFallDmg = true;
        Player.gills = true;
        Player.breath = Player.breathMax;
        if (!Player.GetModPlayer<HarborPlayer>().FlightRestricted)
        {
            Player.wingTimeMax = Math.Max(2, (int)(Player.wingTimeMax * 1.4f));
            Player.wingTime = Player.wingTimeMax;
        }
        Player.buffImmune[BuffID.Confused] = true;
        Player.buffImmune[BuffID.Silenced] = true;
        Player.buffImmune[BuffID.Frozen] = true;
        Player.buffImmune[BuffID.Stoned] = true;
        Player.buffImmune[BuffID.Webbed] = true;
        Player.buffImmune[BuffID.Blackout] = true;
        Player.buffImmune[BuffID.Darkness] = true;
        Player.buffImmune[BuffID.Slow] = true;
        Player.buffImmune[BuffID.Chilled] = true;
        Player.buffImmune[BuffID.Cursed] = true;
        Player.buffImmune[BuffID.WindPushed] = true;
    }

    public override void PreUpdateMovement()
    {
        if (Player.whoAmI != Main.myPlayer || !IsEquippedAuthoritative(Player) || Player.CCed ||
            Player.mount.Active || Player.pulley || Player.grappling[0] >= 0 ||
            Player.GetModPlayer<HarborPlayer>().FlightExhausted)
            return;

        if (Player.controlJump && Player.wingsLogic == 0)
            Player.velocity.Y = -10f * Player.gravDir;
        else if (Player.controlUp && !Player.controlJump && !Player.controlDown)
            Player.velocity.Y = 0f;
    }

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

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust,
        ref PlayerDeathReason damageSource)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer || pvp || RetakeCooldown > 0 ||
            !IsEquippedAuthoritative(Player) || Player.statLife > 0 || ScriptedLife ||
            Player.GetModPlayer<SkyAiChatGPTPlayer>().ResolvingLethalRecoil)
            return true;

        RetakeCooldown = 1800;
        RetakeTimer = 90;
        Player.statLife = Player.statLifeMax2;
        Player.immune = true;
        Player.SetImmuneTimeForAllTypes(120);
        playSound = genDust = false;
        SyncLocalLife();

        if (Main.netMode == NetmodeID.SinglePlayer)
            LaunchRetake();
        else
            LucidMetaPackets.RequestRetake();
        return false;
    }

    // In this tML build the native HurtInfo packet invokes PlayerLoader.OnHurt before
    // subtracting life on the server. A client request alone cannot trigger the strike.
    public override void OnHurt(Player.HurtInfo info)
    {
        if (Main.netMode == NetmodeID.Server && IsEquippedAuthoritative(Player) && RetakeCooldown == 0)
            _lethalWindow = !info.PvP && Player.statLife > 0 && info.Damage >= Player.statLife && !ScriptedLife ? 30 : 0;
    }

    internal void ConfirmRetake()
    {
        if (Main.netMode != NetmodeID.Server || !IsEquippedAuthoritative(Player) || RetakeCooldown > 0 ||
            _lethalWindow <= 0 || Player.statLife <= 0)
            return;
        _lethalWindow = 0;
        if (ScriptedLife)
            return;
        RetakeCooldown = 1800;
        LaunchRetake();
    }

    private void LaunchRetake()
    {
        NPC target = NearestEnemy(Player.Center, RealityShutterRadius);
        if (target != null && target.WithinRange(Player.Center, RealityShutterRadius))
            LucidRetakeStar.Launch(Player, target);
    }

    private void SyncLocalLife()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            NetMessage.SendData(MessageID.PlayerLifeMana, number: Player.whoAmI);
    }

    private NPC NearestEnemy(Vector2 point, float range)
    {
        NPC target = null;
        float best = range * range;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            float dist = Vector2.DistanceSquared(npc.Center, point);
            if (dist > best || !CanStrike(Player, npc))
                continue;
            NPC root = DamageRoot(npc);
            if (!CanStrike(Player, root) || Vector2.DistanceSquared(root.Center, Player.Center) > MaxInteractionRange * MaxInteractionRange)
                continue;
            best = dist;
            target = root;
        }
        return target;
    }

    private void CaptureRound()
    {
        if (_captureTimeout > 0 && CapturedCount < CaptureLimit)
            CapturedCount++;
    }

    private void SyncCaptureCount()
    {
        if (Main.netMode == NetmodeID.Server)
            LucidMetaPackets.Notify(Player, (byte)CapturedCount);
    }

    private void ReleaseRounds(Vector2 cursor)
    {
        int count = CapturedCount;
        _captureTimeout = 0;
        if (count == 0)
            return;

        CapturedCount = 0;
        SyncCaptureCount();
        NPC target = NearestEnemy(cursor, 600f);
        if (target != null)
            StrikeTrueDamage(target, Player, count * 48_000, 0f, isReality: false);
    }

    private void HandleShutterKey()
    {
        var key = LucidSnapshotKeybinds.RealityShutterKey;
        if (key == null || RealityCooldown > 0)
        {
            ShutterHoldTicks = 0;
            return;
        }
        if (key.JustPressed)
        {
            ShutterHoldTicks = 1;
            SendPageIntent(false);
        }
        else if (ShutterHoldTicks > 0 && key.Current)
        {
            if (++ShutterHoldTicks >= ChargeDuration)
            {
                ShutterHoldTicks = 0;
                SendPageIntent(true);
            }
        }
        else if (ShutterHoldTicks > 0)
        {
            ShutterHoldTicks = 0;
            if (Main.netMode == NetmodeID.SinglePlayer)
                TriggerRealityShutterServer(Player);
            else
            {
                RealityCooldown = 20;
                PacketHandler.RequestLucidRealityShutter();
            }
        }
    }

    private void SendPageIntent(bool commit)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            HandlePageIntent(commit);
        else
        {
            if (commit)
                RealityCooldown = 20;
            LucidMetaPackets.RequestPage(commit);
        }
    }

    internal void HandlePageIntent(bool commit)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || RealityCooldown > 0 || !IsEquippedAuthoritative(Player))
            return;
        if (!commit)
        {
            _pageCharge = 1;
            _pageRequested = false;
        }
        else if (_pageCharge > 0)
            _pageRequested = true;
    }

    private void TurnPage()
    {
        _pageRequested = false;
        _pageCharge = 0;
        _pageTargets?.Clear();
        RealityCooldown = RealityCooldownDuration;
        PageTimer = 90;
        if (Main.netMode == NetmodeID.Server)
            LucidMetaPackets.Notify(Player, LucidMetaPackets.Page);
    }

    private void CapturePageTargets()
    {
        const float rangeSq = MaxInteractionRange * MaxInteractionRange;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (!CanErase(Player, proj) || Vector2.DistanceSquared(Player.Center, proj.Center) > rangeSq)
                continue;
            proj.active = false;
            proj.timeLeft = 0;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, proj.identity, proj.owner);
        }
        // Each active root occurs exactly once. Finish the snapshot before any hit
        // can spawn a replacement, a later phase or another enemy.
        _pageTargets ??= new(Main.maxNPCs);
        foreach (NPC root in Main.ActiveNPCs)
        {
            if (ValidPageTarget(root))
                _pageTargets.Add((root, root.whoAmI, root.type));
        }
    }

    private bool ValidPageTarget(NPC root) =>
        CanStrike(Player, root) && DamageRoot(root) == root &&
        Vector2.DistanceSquared(Player.Center, root.Center) <= MaxInteractionRange * MaxInteractionRange;

    private static int PageDamage(int lifeMax) =>
        (int)Math.Min(100_000_000L, lifeMax * 4L + 4_800_000L);

    private void UpdatePageStrikes()
    {
        if (PageTimer == 0 || !SkyAiEncounterSystem.Online(Player))
        {
            PageTimer = 0;
            _pageTargets?.Clear();
            return;
        }

        if (PageTimer == 48)
            CapturePageTargets();
        if (_pageTargets is not { Count: > 0 })
            return;

        // Remove invalid targets even between hits. Leaving range or entering a
        // protected phase ends this cast for that target, even if it later returns.
        bool strike = PageTimer is 48 or 42 or 36 or 30;
        for (int i = _pageTargets.Count - 1; i >= 0; i--)
        {
            var (body, slot, type) = _pageTargets[i];
            if ((uint)slot >= Main.maxNPCs || Main.npc[slot] != body || body.whoAmI != slot ||
                body.type != type || !ValidPageTarget(body))
            {
                _pageTargets.RemoveAt(i);
                continue;
            }
            if (!strike)
                continue;

            StrikeTrueDamage(body, Player, PageDamage(body.lifeMax), 0f, isReality: true);
            if (PageTimer == 30 || !ValidPageTarget(body))
                _pageTargets.RemoveAt(i);
        }
    }

    internal void ReceiveMetaResult(byte result)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer || !IsEquippedAuthoritative(Player))
            return;
        if (result <= CaptureLimit)
            CapturedCount = DragActive ? result : 0;
        else if (result == LucidMetaPackets.Page)
        {
            RealityCooldown = RealityCooldownDuration;
            PageTimer = 90;
        }
        else if (result == LucidMetaPackets.Heal && !ScriptedLife && Player.statLife > 0 && Player.statLife < Player.statLifeMax2)
        {
            Player.Heal(Player.statLifeMax2 - Player.statLife);
            SyncLocalLife();
        }
    }

    private void ResetMetaActions()
    {
        _lethalWindow = _pageCharge = ShutterHoldTicks = RetakeTimer = PageTimer = _captureTimeout = CapturedCount = 0;
        _pageRequested = false;
        _pageTargets?.Clear();
        ClearBar();
    }

    private void UpdateMetaActions()
    {
        if (_lethalWindow > 0)
            _lethalWindow = ScriptedLife ? 0 : _lethalWindow - 1;
        if (RetakeCooldown > 0)
            RetakeCooldown--;
        if (_barCooldown > 0)
            _barCooldown--;
        if (!IsEquippedAuthoritative(Player))
        {
            ResetMetaActions();
            return;
        }
        if (RetakeTimer > 0)
            RetakeTimer--;
        if (PageTimer > 0)
        {
            PageTimer--;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                UpdatePageStrikes();
        }

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (_pageCharge > 0)
        {
            if (_pageRequested && _pageCharge >= ChargeDuration)
                TurnPage();
            else if (++_pageCharge > 120)
                _pageCharge = 0;
        }
        if (_captureTimeout > 0 && --_captureTimeout == 0 && CapturedCount > 0)
        {
            CapturedCount = 0;
            SyncCaptureCount();
        }
        if (_barTimeout > 0)
        {
            _barAge++;
            if (--_barTimeout == 0 || !ValidBar(_barNpc, _barType))
                ClearBar();
        }
    }
}
