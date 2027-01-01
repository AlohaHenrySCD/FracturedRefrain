using System;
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
    internal int CapturedCount { get; private set; }

    private const int CaptureLimit = 32;
    private int _captureTimeout;
    private int _lethalWindow;
    private Vector2 _throwVelocity;

    private void ApplyDreamPassives()
    {
        Player.noKnockback = true;
        Player.noFallDmg = true;
        Player.gills = true;
        Player.breath = Player.breathMax;
        Player.wingTimeMax = Math.Max(2, (int)(Player.wingTimeMax * 1.4f));
        Player.wingTime = Player.wingTimeMax;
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
            Player.mount.Active || Player.pulley || Player.grappling[0] >= 0)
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
        NPC target = NearestEnemy(Player.Center, RetakeRadius);
        if (target != null && target.WithinRange(Player.Center, RetakeRadius))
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

    internal void ReceiveMetaResult(byte result)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer || !IsEquippedAuthoritative(Player))
            return;
        if (result <= CaptureLimit)
            CapturedCount = DragActive ? result : 0;
        else if (result == LucidMetaPackets.Heal && !ScriptedLife && Player.statLife > 0 && Player.statLife < Player.statLifeMax2)
        {
            Player.Heal(Player.statLifeMax2 - Player.statLife);
            SyncLocalLife();
        }
    }

    private void ResetMetaActions()
    {
        _lethalWindow = RetakeTimer = _captureTimeout = CapturedCount = 0;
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

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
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
