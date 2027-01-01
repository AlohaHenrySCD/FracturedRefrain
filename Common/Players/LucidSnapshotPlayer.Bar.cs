using System;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;

namespace FracturedRefrain.Common.Players;

public sealed partial class LucidSnapshotPlayer
{
    internal int BarTargetIndex { get; private set; } = -1;
    internal float BarFraction { get; private set; } = 1f;

    private int _startBarX, _localBarType, _barSync;
    private BarGesture _preview;
    private NPC _barNpc;
    private int _barType, _barTimeout, _barCooldown, _barAge, _lastSample;
    private BarGesture _gesture;

    // The preview and authority consume identical quantized samples. A straight pull
    // removes one bar over 280 UI pixels. Reversing direction adds damage for shaking.
    private struct BarGesture
    {
        private int _last, _travel, _left;

        public float Sample(int x)
        {
            _travel = Math.Min(4096, _travel + Math.Abs(x - _last));
            _left = Math.Max(_left, -x);
            _last = x;
            return Math.Min(1f, _left / 280f + Math.Max(0, _travel - Math.Abs(x)) / 840f);
        }
    }

    private bool ValidBar(NPC npc, int type) =>
        npc is { active: true, boss: true, lifeMax: > 0 } && npc.type == type &&
        (uint)npc.whoAmI < Main.maxNPCs && Main.npc[npc.whoAmI] == npc && DamageRoot(npc) == npc &&
        Vector2.DistanceSquared(Player.Center, npc.Center) <= MaxInteractionRange * MaxInteractionRange && CanStrike(Player, npc);

    private void ClearBar()
    {
        BarTargetIndex = -1;
        _barNpc = null;
        _barTimeout = 0;
    }

    private bool HandleBossBar(bool holding)
    {
        if (BarTargetIndex < 0)
        {
            if (!holding || !LucidSnapshotKeybinds.DreamDragKey.JustPressed || _barCooldown > 0)
                return false;
            int index = LucidMetaVisuals.HoveredBossIndex;
            if ((uint)index >= Main.maxNPCs)
                return false;
            NPC npc = Main.npc[index];
            if (!ValidBar(npc, npc.type))
                return false;
            BarTargetIndex = index;
            _localBarType = npc.type;
            _startBarX = PlayerInput.MouseX;
            _preview = default;
            _barSync = 3;
            BarFraction = Math.Clamp(npc.life / (float)npc.lifeMax, 0f, 1f);
            SendBar(BarAction.Begin, 0);
            LucidMetaVisuals.SayDrag("DragBar");
            return true;
        }

        NPC target = Main.npc[BarTargetIndex];
        if (!ValidBar(target, _localBarType) || !holding && LucidSnapshotKeybinds.DreamDragKey?.JustReleased != true)
        {
            BarTargetIndex = -1;
            return true;
        }
        if (holding && --_barSync > 0)
            return true;

        _barSync = 3;
        float ui = Math.Max(0.1f, Main.UIScale);
        short x = (short)Math.Clamp((PlayerInput.MouseX - _startBarX) / ui, -1024f, 1024f);
        BarFraction = Math.Clamp(target.life / (float)target.lifeMax - _preview.Sample(x), 0f, 1f);
        if (holding)
        {
            SendBar(BarAction.Pull, x);
            return true;
        }

        int edge = Math.Min(Math.Min(PlayerInput.MouseX, Main.screenWidth - PlayerInput.MouseX),
            Math.Min(PlayerInput.MouseY, Main.screenHeight - PlayerInput.MouseY));
        BarAction action = LucidMetaVisuals.OverHearts ? BarAction.Hearts :
            edge <= 20f * ui ? BarAction.Edge :
            target.Hitbox.Distance(Main.MouseWorld) <= 120f ? BarAction.Throw : BarAction.Drop;
        SendBar(action, x);
        BarTargetIndex = -1;
        _barCooldown = 45;
        return true;
    }

    private void SendBar(BarAction action, short x)
    {
        Vector2 offset = action == BarAction.Throw ? Main.MouseWorld - Player.Center : Vector2.Zero;
        short aimX = (short)Math.Clamp(offset.X, short.MinValue, short.MaxValue);
        short aimY = (short)Math.Clamp(offset.Y, short.MinValue, short.MaxValue);
        if (Main.netMode == NetmodeID.SinglePlayer)
            HandleBar(action, BarTargetIndex, _localBarType, x, aimX, aimY);
        else
            LucidMetaPackets.RequestBar(action, BarTargetIndex, _localBarType, x, aimX, aimY);
    }

    internal void HandleBar(BarAction action, int index, int type, short x, short aimX, short aimY)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsEquippedAuthoritative(Player) ||
            (uint)index >= Main.maxNPCs || x is < -1024 or > 1024 || action > BarAction.Throw || _barCooldown > 0)
            return;
        NPC target = Main.npc[index];
        if (!ValidBar(target, type) || action != BarAction.Throw && (aimX != 0 || aimY != 0))
            return;
        if (action == BarAction.Begin)
        {
            if (x != 0 || _barTimeout > 0)
                return;
            ClearAuthorityDrag();
            _captureTimeout = CapturedCount = 0;
            _barAge = 0;
            _lastSample = -2;
            _barNpc = target;
            _barType = type;
            _barTimeout = 30;
            _gesture = default;
            return;
        }
        if (_barTimeout <= 0 || _barAge == 0 || _barNpc != target || _barType != type)
            return;
        if (action == BarAction.Pull && _barAge - _lastSample < 2)
            return;
        if (action == BarAction.Throw)
        {
            Vector2 offset = new(aimX, aimY);
            // Small tolerance for the target and player's motion in transit.
            if (offset.LengthSquared() > MaxInteractionRange * MaxInteractionRange ||
                target.Hitbox.Distance(Player.Center + offset) > 180f)
            {
                ClearBar();
                return;
            }
        }
        _lastSample = _barAge;
        float pull = _gesture.Sample(x);
        if (action == BarAction.Pull)
        {
            _barTimeout = 30;
            return;
        }

        // Screen zones are choices, never proof of a hit. All choices act only on the
        // previously bound, still damageable boss and consume the same authority lock.
        ClearBar();
        _barCooldown = 45;
        long damage = (long)(target.lifeMax * (double)pull);
        if (action == BarAction.Edge)
            damage = Math.Max(damage, target.life * 2L);
        else if (action == BarAction.Throw)
            damage += target.lifeMax / 2L + 1_920_000L;
        else if (action == BarAction.Hearts)
            damage = Math.Max(damage, Math.Max(1, target.lifeMax / 4));
        if (damage <= 0)
            return;

        int before = target.life;
        StrikeTrueDamage(target, Player, (int)Math.Min(damage, 100_000_000L), 0f, isReality: true);
        if (action != BarAction.Hearts || target.life >= before || ScriptedLife)
            return;
        if (Main.netMode == NetmodeID.Server)
            LucidMetaPackets.Notify(Player, LucidMetaPackets.Heal);
        else
            ReceiveMetaResult(LucidMetaPackets.Heal);
    }
}
