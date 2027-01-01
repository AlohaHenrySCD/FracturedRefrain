using System;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Accessories;
using FracturedRefrain.Content.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

/// <summary>
/// Manages Lucid Snapshot Case state: Dream Drag (hold V), passive cursor projectile erasure (220px),
/// Reality Shutter (press C), and zero-bandwidth equipped detection for remote companion rendering.
/// </summary>
public sealed partial class LucidSnapshotPlayer : ModPlayer
{
    public const float DragAcquireRadius = 120f;
    public const float EraseFieldRadius = 220f;
    public const float RealityShutterRadius = 1400f;
    public const int RealityCooldownDuration = 840;
    public const int RealityVisualDuration = 480;

    private const float MaxInteractionRange = 2600f;
    internal const byte CancelDragFlag = 3;

    public bool Equipped;
    public bool HideSkyVisual;

    // Client-side input & visual state
    public bool DragActive;
    public byte DragTargetKind; // 0 = None, 1 = NPC, 2 = WorldItem
    public int DragTargetIndex = -1;
    public Vector2 DragCursorWorld;
    public int DragSyncCooldown;

    public int RealityCooldown;
    public int RealityVisualTimer;
    public int EraseNetCooldown;
    public int EraseLineChanceCooldown;

    // Client-side companion physics (also accessed via visual system if needed)
    public Vector2 CompanionPos;
    public Vector2 CompanionVel;
    public float CompanionTilt;
    public int CompanionFacing = 1;
    public bool CompanionInitialized;

    // Server/authority drag tracking state
    private bool _serverDragActive;
    private byte _serverDragTargetKind;
    private int _serverDragTargetIndex = -1;
    private Vector2 _serverDragCursorWorld;
    private int _serverDragTimeout;
    private int _serverDragSyncTick;
    private bool _serverDragSyncPending;
    private NPC _serverDragRoot;
    private int _serverDragRootIndex = -1;
    private int _serverDragRootType;
    private bool _serverDragHadHostile;
    private Entity _serverDragTarget;
    private int _serverDragType;
    private int _serverReleaseBurstCooldown;
    private int _serverEraseCooldown;

    private static readonly System.Collections.Generic.HashSet<int> ScratchRoots = new(64);

    internal static bool IsEquippedAuthoritative(Player p)
    {
        return p is { active: true, dead: false, ghost: false } && (uint)p.whoAmI < Main.maxPlayers
            && Main.player[p.whoAmI] == p && p.GetModPlayer<LucidSnapshotPlayer>().Equipped;
    }

    internal static bool CanStrike(Player player, NPC npc)
    {
        return npc is { active: true, life: > 0, friendly: false, townNPC: false, immortal: false, dontTakeDamage: false }
            && !npc.CountsAsACritter && (npc.ModNPC is not SkyAiBoss boss || boss.Allows(player.whoAmI));
    }

    internal static NPC DamageRoot(NPC npc) =>
        (uint)npc.realLife < Main.maxNPCs ? Main.npc[npc.realLife] : npc;

    private static bool CanDragNpc(Player player, NPC npc)
    {
        if (npc is { active: true, life: > 0, townNPC: true, friendly: true, immortal: false, dontTakeDamage: false })
            return !npc.CountsAsACritter && npc.ModNPC is not SkyAiBoss && DamageRoot(npc) == npc;
        return CanStrike(player, npc) && CanStrike(player, DamageRoot(npc));
    }

    private static bool CanDragItem(Player player, Item item) =>
        item is { active: true, IsAir: false, instanced: false }
        && (item.playerIndexTheItemIsReservedFor == Main.maxPlayers || item.playerIndexTheItemIsReservedFor == player.whoAmI);

    private static bool CanErase(Player player, Projectile proj)
    {
        if (!proj.hostile || proj.friendly || proj.damage <= 0)
            return false;
        return proj.ModProjectile is not SkyAiProjectile shot ||
            (shot.Session is { Valid: true, Fighting: true } session && session.Id == shot.EncounterId
             && session.BossSlot == shot.BossSlot && session.Inside(player.Center)
             && SkyAiEncounterSystem.IsMember(player.whoAmI, shot.Kind, shot.EncounterId));
    }

    /// <summary>
    /// Client-facing check for companion portrait rendering.
    /// Scans remote players' unlocked functional accessory slots (3..9) without touching vanity slots (10..19).
    /// </summary>
    public static bool HasLucidCaseEquipped(Player p)
    {
        if (p is null || !p.active || SeaStation.SeaVisit.Inside)
        {
            return false;
        }

        if (p.whoAmI == Main.myPlayer || Main.netMode == NetmodeID.Server)
        {
            return p.GetModPlayer<LucidSnapshotPlayer>().Equipped;
        }

        int caseType = ModContent.ItemType<LucidSnapshotCase>();
        int maxSlot = Math.Min(10, p.armor.Length);
        for (int i = 3; i < maxSlot; i++)
        {
            if (!p.IsItemSlotUnlockedAndUsable(i))
            {
                continue;
            }

            Item acc = p.armor[i];
            if (acc is not null && !acc.IsAir && acc.type == caseType)
            {
                return true;
            }
        }

        return false;
    }

    internal static Vector2 ClampToWorldSafe(Vector2 pos)
    {
        float maxX = Math.Max(64f, Main.maxTilesX * 16f - 64f);
        float maxY = Math.Max(64f, Main.maxTilesY * 16f - 64f);
        return new Vector2(Math.Clamp(pos.X, 64f, maxX), Math.Clamp(pos.Y, 64f, maxY));
    }

    public override void ResetEffects()
    {
        Equipped = false;
        HideSkyVisual = false;
    }

    public override void PostUpdateEquips()
    {
        if (Equipped)
            ApplyDreamPassives();
    }

    private bool _visitingSea;

    public override void OnEnterWorld()
    {
        // The same player crosses twice. Drop references into the previous world,
        // but a short visit must not refill either combat ability.
        bool sea = SeaStation.SeaVisit.Inside;
        if (sea || _visitingSea)
        {
            ResetDragAndVisualStates();
            RealityVisualTimer = 0;
        }
        else
            ResetAllStates();
        _visitingSea = sea;
    }

    public override void PlayerDisconnect() => ResetAllStates();

    public override void UpdateDead()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer && DragActive)
        {
            StopClientDrag(released: false);
        }

        RealityVisualTimer = 0;
        ResetDragAndVisualStates();
    }

    private void ResetAllStates()
    {
        ResetDragAndVisualStates();
        RetakeCooldown = 0;
        _barCooldown = 0;
        RealityCooldown = 0;
        RealityVisualTimer = 0;
        EraseNetCooldown = 0;
        EraseLineChanceCooldown = 0;
        _serverReleaseBurstCooldown = 0;
        _serverEraseCooldown = 0;
    }

    private void ResetDragAndVisualStates()
    {
        ResetMetaActions();
        DragActive = false;
        DragTargetKind = 0;
        DragTargetIndex = -1;
        DragSyncCooldown = 0;

        ClearAuthorityDrag();

        CompanionInitialized = false;
        CompanionVel = Vector2.Zero;
        CompanionTilt = 0f;
        CompanionFacing = Player.direction >= 0 ? 1 : -1;
    }

    private bool SameDragRoot() =>
        (uint)_serverDragRootIndex < Main.maxNPCs && Main.npc[_serverDragRootIndex] == _serverDragRoot
        && _serverDragRoot is { active: true, life: > 0 } && _serverDragRoot.whoAmI == _serverDragRootIndex
        && _serverDragRoot.type == _serverDragRootType;

    private void SyncDragPosition()
    {
        _serverDragSyncPending = false;
        if (Main.netMode != NetmodeID.Server)
            return;

        // The segment may already have disappeared. Sync only the exact body we moved.
        if (_serverDragTargetKind == 1 && SameDragRoot())
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, _serverDragRootIndex);
        else if (_serverDragTargetKind == 2 && (uint)_serverDragTargetIndex < Main.maxItems
            && _serverDragTarget is Item { active: true, IsAir: false, instanced: false } item
            && Main.item[_serverDragTargetIndex] == item && item.type == _serverDragType)
            NetMessage.SendData(MessageID.SyncItem, -1, -1, null, _serverDragTargetIndex);
    }

    private void ClearAuthorityDrag()
    {
        if (_serverDragSyncPending)
            SyncDragPosition();

        _serverDragRoot = null;
        _serverDragRootIndex = -1;
        _serverDragActive = false;
        _serverDragTargetKind = 0;
        _serverDragTargetIndex = -1;
        _serverDragTarget = null;
        _serverDragTimeout = 0;
        _serverDragSyncTick = 0;
        _serverDragHadHostile = false;
        _throwVelocity = Vector2.Zero;
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
        {
            return;
        }

        if (!IsEquippedAuthoritative(Player))
        {
            if (DragActive)
            {
                StopClientDrag(released: false);
            }
            return;
        }

        // Keybind 1: Hold V for Dream Drag
        bool holdingDrag = LucidSnapshotKeybinds.DreamDragKey is not null && LucidSnapshotKeybinds.DreamDragKey.Current;
        if (HandleBossBar(holdingDrag))
        {
            if (DragActive)
                StopClientDrag(released: false);
        }
        else if (holdingDrag)
        {
            HandleClientDreamDragTick();
        }
        else if (DragActive)
        {
            StopClientDrag(released: LucidSnapshotKeybinds.DreamDragKey?.JustReleased == true);
        }

        HandleShutterKey();
    }

    private void HandleClientDreamDragTick()
    {
        Vector2 mouseWorld = ClampToWorldSafe(Main.MouseWorld);
        if (Vector2.DistanceSquared(Player.Center, mouseWorld) > MaxInteractionRange * MaxInteractionRange)
        {
            if (DragActive)
                StopClientDrag(released: false);
            return;
        }
        byte prevKind = DragTargetKind;
        int prevIndex = DragTargetIndex;

        // Verify current target is still valid
        if (DragTargetKind == 1)
        {
            if ((uint)DragTargetIndex >= Main.maxNPCs
                || !CanDragNpc(Player, Main.npc[DragTargetIndex]))
            {
                DragTargetKind = 0;
                DragTargetIndex = -1;
            }
        }
        else if (DragTargetKind == 2)
        {
            if ((uint)DragTargetIndex >= Main.maxItems
                || !CanDragItem(Player, Main.item[DragTargetIndex]))
            {
                DragTargetKind = 0;
                DragTargetIndex = -1;
            }
        }

        if (DragTargetKind == 0)
        {
            AcquireDragTargetAt(mouseWorld, out byte foundKind, out int foundIndex);
            DragTargetKind = foundKind;
            DragTargetIndex = foundIndex;
        }

        DragActive = true;
        DragCursorWorld = mouseWorld;

        bool targetChanged = prevKind != DragTargetKind || prevIndex != DragTargetIndex;
        if (targetChanged && DragTargetKind == 1 && (uint)DragTargetIndex < Main.maxNPCs)
        {
            NPC npc = Main.npc[DragTargetIndex];
            LucidMetaVisuals.SayDrag(npc.type == ModContent.NPCType<Fer>() ? "DragFerEgg" :
                npc.friendly ? "DragTownNPC" : "DragBoss");
        }

        if (targetChanged || DragSyncCooldown <= 0)
        {
            DragSyncCooldown = 3;
            byte flags = DragTargetKind == 0 ? (byte)2 : (byte)0;
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                HandleDragUpdatePacket(Player, DragTargetKind, (short)DragTargetIndex, mouseWorld.X, mouseWorld.Y, flags);
            }
            else
            {
                PacketHandler.SendLucidDragUpdate(DragTargetKind, (short)DragTargetIndex, mouseWorld.X, mouseWorld.Y, flags);
            }
        }
    }

    private void StopClientDrag(bool released)
    {
        // Losing the input or exceeding the range must discard, not fire, stored rounds.
        released = released && Vector2.DistanceSquared(Player.Center, DragCursorWorld) <= MaxInteractionRange * MaxInteractionRange
            && Vector2.DistanceSquared(Player.Center, ClampToWorldSafe(Main.MouseWorld)) <= MaxInteractionRange * MaxInteractionRange;
        bool allowBurst = released && DragTargetKind == 1 && (uint)DragTargetIndex < Main.maxNPCs
            && CanStrike(Player, Main.npc[DragTargetIndex]);
        Vector2 releasePos = allowBurst ? ClampToWorldSafe(Main.npc[DragTargetIndex].Center) : DragCursorWorld;
        Vector2 cursor = released ? DragCursorWorld : ClampToWorldSafe(Player.Center);
        byte flags = released ? (byte)(allowBurst ? 1 : 0) : CancelDragFlag;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            HandleDragUpdatePacket(Player, 0, -1, cursor.X, cursor.Y, flags);
        }
        else
        {
            PacketHandler.SendLucidDragUpdate(0, -1, cursor.X, cursor.Y, flags);
        }

        if (allowBurst)
        {
            LucidRealityVisualSystem.TriggerReleaseBurstClientFx(releasePos);
        }

        CapturedCount = 0;
        DragActive = false;
        DragTargetKind = 0;
        DragTargetIndex = -1;
        DragSyncCooldown = 0;
    }

    private void AcquireDragTargetAt(Vector2 mouseWorld, out byte kind, out int index)
    {
        kind = 0;
        index = -1;

        float bestHostileDist = DragAcquireRadius;
        int bestHostile = -1;

        float bestTownDist = DragAcquireRadius;
        int bestTown = -1;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!CanDragNpc(Player, npc))
            {
                continue;
            }

            float dist = npc.Hitbox.Distance(mouseWorld);
            if (dist > DragAcquireRadius)
            {
                continue;
            }

            if (!npc.friendly)
            {
                if (dist < bestHostileDist)
                {
                    bestHostileDist = dist;
                    bestHostile = npc.whoAmI;
                }
            }
            else
            {
                if (dist < bestTownDist)
                {
                    bestTownDist = dist;
                    bestTown = npc.whoAmI;
                }
            }
        }

        if (bestHostile >= 0)
        {
            kind = 1;
            index = bestHostile;
            return;
        }

        if (bestTown >= 0)
        {
            kind = 1;
            index = bestTown;
            return;
        }

        float bestItemDist = DragAcquireRadius;
        int bestItem = -1;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item item = Main.item[i];
            if (!CanDragItem(Player, item))
            {
                continue;
            }

            float dist = item.Hitbox.Distance(mouseWorld);
            if (dist <= bestItemDist)
            {
                bestItemDist = dist;
                bestItem = i;
            }
        }

        if (bestItem >= 0)
        {
            kind = 2;
            index = bestItem;
        }
    }

    public override void PostUpdate()
    {
        UpdateMetaActions();
        if (RealityCooldown > 0)
        {
            RealityCooldown--;
        }

        if (RealityVisualTimer > 0)
        {
            RealityVisualTimer--;
        }

        if (DragSyncCooldown > 0)
        {
            DragSyncCooldown--;
        }

        if (EraseNetCooldown > 0)
        {
            EraseNetCooldown--;
        }

        if (EraseLineChanceCooldown > 0)
        {
            EraseLineChanceCooldown--;
        }

        if (_serverReleaseBurstCooldown > 0)
        {
            _serverReleaseBurstCooldown--;
        }

        if (_serverEraseCooldown > 0)
        {
            _serverEraseCooldown--;
        }

        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
        {
            RunClientPassiveEraseField();
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            RunAuthorityDragStep();
        }
    }

    private void RunClientPassiveEraseField()
    {
        if (!IsEquippedAuthoritative(Player))
        {
            return;
        }

        Vector2 mouseWorld = ClampToWorldSafe(Main.MouseWorld);
        if (Vector2.DistanceSquared(Player.Center, mouseWorld) > MaxInteractionRange * MaxInteractionRange)
            return;
        float radiusSq = EraseFieldRadius * EraseFieldRadius;
        bool foundAny = false;

        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (!CanErase(Player, proj))
            {
                continue;
            }

            if (Vector2.DistanceSquared(proj.Center, mouseWorld) > radiusSq)
            {
                continue;
            }

            foundAny = true;
            LucidRealityVisualSystem.TriggerEraseDust(proj.Center);

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                proj.active = false;
                proj.timeLeft = 0;
                CaptureRound();
            }
        }

        if (!foundAny)
        {
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && EraseNetCooldown <= 0)
        {
            EraseNetCooldown = 4;
            PacketHandler.SendLucidEraseProjectiles(mouseWorld.X, mouseWorld.Y);
        }

        if (EraseLineChanceCooldown <= 0 && Random.Shared.Next(14) == 0)
        {
            EraseLineChanceCooldown = 600;
            LucidMetaVisuals.SayRandom("EraseProj", 0);
        }
    }

    private bool HasValidDragTarget()
    {
        if (!_serverDragActive || _serverDragTimeout <= 0 || !IsEquippedAuthoritative(Player)
            || Vector2.DistanceSquared(Player.Center, _serverDragCursorWorld) > MaxInteractionRange * MaxInteractionRange)
            return false;

        int index = _serverDragTargetIndex;
        if (_serverDragTargetKind == 1 && (uint)index < Main.maxNPCs)
        {
            NPC npc = Main.npc[index];
            return npc == _serverDragTarget && npc.type == _serverDragType && CanDragNpc(Player, npc)
                && DamageRoot(npc) == _serverDragRoot && SameDragRoot()
                && InDragRange(Player, npc, _serverDragCursorWorld);
        }
        return _serverDragTargetKind == 2 && (uint)index < Main.maxItems
            && Main.item[index] == _serverDragTarget && Main.item[index].type == _serverDragType
            && CanDragItem(Player, Main.item[index]) && InDragRange(Player, Main.item[index], _serverDragCursorWorld);
    }

    private static bool InDragRange(Player player, Entity target, Vector2 cursor)
    {
        const float maxTargetRange = MaxInteractionRange + 400f;
        if (Vector2.DistanceSquared(player.Center, target.Center) > maxTargetRange * maxTargetRange)
            return false;
        // A segmented target moves its root. Keep both the root and the destination legal.
        if (target is NPC npc)
        {
            NPC root = DamageRoot(npc);
            if (Vector2.DistanceSquared(player.Center, root.Center) > maxTargetRange * maxTargetRange)
                return false;
            if (root.ModNPC is SkyAiBoss boss && !boss.Session.Inside(cursor))
                return false;
        }
        return true;
    }

    private void RunAuthorityDragStep()
    {
        if (!_serverDragActive)
        {
            return;
        }

        if (!HasValidDragTarget())
        {
            ClearAuthorityDrag();
            return;
        }

        _serverDragTimeout--;
        _serverDragSyncTick++;
        bool doNetSync = Main.netMode == NetmodeID.Server && (_serverDragSyncTick % 3 == 0);

        if (_serverDragTargetKind == 1)
        {
            NPC npc = Main.npc[_serverDragTargetIndex];
            NPC moveTarget = _serverDragRoot;
            Vector2 previousPosition = moveTarget.position;
            Vector2 previousVelocity = moveTarget.velocity;
            float lerpAmount = moveTarget == npc && npc.realLife < 0 ? 0.55f : 0.30f;
            Vector2 nextCenter = Vector2.Lerp(moveTarget.Center, _serverDragCursorWorld, lerpAmount);
            moveTarget.velocity = (_serverDragCursorWorld - moveTarget.Center) * 0.25f;
            moveTarget.Center = ClampToWorldSafe(nextCenter);

            _serverDragSyncPending |= moveTarget.position != previousPosition || moveTarget.velocity != previousVelocity;
            if (doNetSync)
                SyncDragPosition();

            // Record a real authority-side drag step. Holding the target never strikes it.
            _serverDragHadHostile |= CanStrike(Player, npc);
        }
        else if (_serverDragTargetKind == 2)
        {
            Item item = Main.item[_serverDragTargetIndex];
            Vector2 previousPosition = item.position;
            Vector2 previousVelocity = item.velocity;
            item.Center = ClampToWorldSafe(Vector2.Lerp(item.Center, _serverDragCursorWorld, 0.65f));
            item.velocity = Vector2.Zero;

            _serverDragSyncPending |= item.position != previousPosition || item.velocity != previousVelocity;
            if (doNetSync)
                SyncDragPosition();
        }
    }

    internal static void StrikeTrueDamage(NPC npc, Player caster, int baseDamage, float critChance, bool isReality)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsEquippedAuthoritative(caster) || !CanStrike(caster, npc))
        {
            return;
        }

        bool isCrit = Main.rand.NextFloat(100f) < critChance;
        NPC.HitInfo hitInfo;
        LucidRealitySilenceGlobalNPC.InLucidTrueDamageStrike = true;
        try
        {
            hitInfo = npc.CalculateHitInfo(baseDamage, hitDirection: 1, crit: isCrit, knockBack: 0f, damageType: DamageClass.Generic, damageVariation: false);
        }
        finally
        {
            LucidRealitySilenceGlobalNPC.InLucidTrueDamageStrike = false;
        }

        hitInfo.HideCombatText = true;
        hitInfo.InstantKill = false;
        hitInfo.Knockback = 0f;
        hitInfo.Crit = isCrit;

        npc.PlayerInteraction(caster.whoAmI);
        npc.StrikeNPC(hitInfo, fromNet: false, noPlayerInteraction: false);

        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendStrikeNPC(npc, in hitInfo);
        }

        Vector2 popPos = npc.Center + new Vector2(Main.rand.NextFloat(-34f, 34f), Main.rand.NextFloat(-38f, 18f));
        EmitCustomDamagePop(popPos, hitInfo.Damage, isReality, isCrit);
    }

    internal static void EmitCustomDamagePop(Vector2 worldPos, int damage, bool isReality, bool isCrit)
    {
        if (damage <= 0)
        {
            return;
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            LucidRealityVisualSystem.SpawnDamageNumber(worldPos, damage, isReality, isCrit);
            return;
        }

        if (Main.netMode != NetmodeID.Server)
        {
            return;
        }

        byte styleFlags = (byte)((isReality ? 1 : 0) | (isCrit ? 2 : 0));
        const float popRangeSq = 1800f * 1800f;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p is not null && p.active && Vector2.DistanceSquared(p.Center, worldPos) <= popRangeSq)
            {
                PacketHandler.SendLucidCustomDamagePop(i, worldPos.X, worldPos.Y, damage, styleFlags);
            }
        }
    }

    internal static void HandleDragUpdatePacket(Player player, byte targetKind, short targetIndex, float cursorX, float cursorY, byte flags)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        if (!IsEquippedAuthoritative(player))
        {
            return;
        }

        if (!float.IsFinite(cursorX) || !float.IsFinite(cursorY) || targetKind > 2)
        {
            return;
        }

        Vector2 clampedCursor = ClampToWorldSafe(new Vector2(cursorX, cursorY));
        if (Vector2.DistanceSquared(player.Center, clampedCursor) > MaxInteractionRange * MaxInteractionRange)
        {
            return;
        }

        var mp = player.GetModPlayer<LucidSnapshotPlayer>();

        if (mp._barTimeout > 0)
            return;
        if (targetKind == 0)
        {
            if (flags == CancelDragFlag)
            {
                mp.ClearAuthorityDrag();
                mp._captureTimeout = 0;
                if (mp.CapturedCount > 0)
                {
                    mp.CapturedCount = 0;
                    mp.SyncCaptureCount();
                }
                return;
            }
            if (flags == 2)
            {
                mp.ClearAuthorityDrag();
                mp._captureTimeout = 30;
                return;
            }
            mp.ReleaseRounds(clampedCursor);
            if (flags == 1 && mp._serverDragHadHostile && mp._serverReleaseBurstCooldown <= 0
                && mp.HasValidDragTarget() && mp._serverDragTarget is NPC hostile && CanStrike(player, hostile))
            {
                mp._serverReleaseBurstCooldown = 10;
                if (mp._serverDragRoot.ModNPC is not SkyAiBoss && mp._throwVelocity.LengthSquared() >= 16f)
                {
                    mp._serverDragRoot.velocity = mp._throwVelocity;
                    mp._serverDragSyncPending = true;
                }
                LucidSnapshotBurstSystem.EnqueueReleaseBurst(hostile.Center, player);
            }
            mp.ClearAuthorityDrag();
            return;
        }

        Entity target;
        int type;
        if (targetKind == 1 && (uint)targetIndex < Main.maxNPCs && CanDragNpc(player, Main.npc[targetIndex]))
        {
            target = Main.npc[targetIndex];
            type = Main.npc[targetIndex].type;
        }
        else if (targetKind == 2 && (uint)targetIndex < Main.maxItems && CanDragItem(player, Main.item[targetIndex]))
        {
            target = Main.item[targetIndex];
            type = Main.item[targetIndex].type;
        }
        else
            return;

        if (!InDragRange(player, target, clampedCursor))
            return;
        bool continuing = mp._serverDragTarget == target && mp.HasValidDragTarget();
        if (!continuing)
        {
            // Allow for motion during network transit only when acquiring a target.
            if (target.Hitbox.Distance(clampedCursor) > 360f)
                return;
            mp.ClearAuthorityDrag();
            if (target is NPC npc)
            {
                mp._serverDragRoot = DamageRoot(npc);
                mp._serverDragRootIndex = mp._serverDragRoot.whoAmI;
                mp._serverDragRootType = mp._serverDragRoot.type;
            }
        }

        if (continuing)
        {
            Vector2 delta = clampedCursor - mp._serverDragCursorWorld;
            mp._throwVelocity = delta.LengthSquared() > 108f * 108f ? Vector2.Normalize(delta) * 36f : delta / 3f;
        }
        mp._captureTimeout = 30;
        mp._serverDragActive = true;
        mp._serverDragTargetKind = targetKind;
        mp._serverDragTargetIndex = targetIndex;
        mp._serverDragTarget = target;
        mp._serverDragType = type;
        mp._serverDragCursorWorld = clampedCursor;
        mp._serverDragTimeout = 30;
    }

    internal static void HandleEraseProjectilesPacket(Player player, float cursorX, float cursorY)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            return;
        }

        if (!IsEquippedAuthoritative(player))
        {
            return;
        }

        if (!float.IsFinite(cursorX) || !float.IsFinite(cursorY))
        {
            return;
        }

        var mp = player.GetModPlayer<LucidSnapshotPlayer>();
        if (mp._serverEraseCooldown > 0)
        {
            return;
        }

        Vector2 clampedCursor = ClampToWorldSafe(new Vector2(cursorX, cursorY));
        if (Vector2.DistanceSquared(player.Center, clampedCursor) > MaxInteractionRange * MaxInteractionRange)
        {
            return;
        }

        mp._serverEraseCooldown = 3;
        int previousCount = mp.CapturedCount;
        float radiusSq = EraseFieldRadius * EraseFieldRadius;
        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (!CanErase(player, proj))
            {
                continue;
            }

            if (Vector2.DistanceSquared(proj.Center, clampedCursor) <= radiusSq)
            {
                proj.active = false;
                proj.timeLeft = 0;
                mp.CaptureRound();
                NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, proj.identity, proj.owner);
            }
        }
        if (previousCount != mp.CapturedCount)
            mp.SyncCaptureCount();
    }

    internal static void TriggerRealityShutterServer(Player caster)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        if (!IsEquippedAuthoritative(caster))
        {
            return;
        }

        var mp = caster.GetModPlayer<LucidSnapshotPlayer>();
        if (mp.RealityCooldown > 0)
        {
            return;
        }

        mp._pageCharge = 0;
        mp._pageRequested = false;
        mp.RealityCooldown = RealityCooldownDuration;
        float rangeSq = RealityShutterRadius * RealityShutterRadius;

        foreach (Projectile proj in Main.ActiveProjectiles)
        {
            if (!CanErase(caster, proj))
            {
                continue;
            }

            if (Vector2.DistanceSquared(proj.Center, caster.Center) <= rangeSq)
            {
                proj.active = false;
                proj.timeLeft = 0;
                if (Main.netMode == NetmodeID.Server)
                {
                    NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, proj.identity, proj.owner);
                }
            }
        }

        ScratchRoots.Clear();
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!CanStrike(caster, npc) || Vector2.DistanceSquared(caster.Center, npc.Center) > rangeSq)
                continue;

            NPC root = DamageRoot(npc);
            if (CanStrike(caster, root) && ScratchRoots.Add(root.whoAmI))
                LucidRealitySilenceGlobalNPC.ApplyRealitySnapshot(root, caster, RealityVisualDuration, developHits: 12);
        }

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            OnClientReceiveRealityShutter((byte)caster.whoAmI);
        }
        else
        {
            PacketHandler.BroadcastLucidRealityShutter((byte)caster.whoAmI);
        }
    }

    internal static void OnClientReceiveRealityShutter(byte casterWhoAmI)
    {
        if (Main.netMode == NetmodeID.Server || casterWhoAmI >= Main.maxPlayers)
        {
            return;
        }

        Player caster = Main.player[casterWhoAmI];
        if (caster is null || !caster.active)
        {
            return;
        }

        Player local = Main.LocalPlayer;
        if (local is null || !local.active)
        {
            return;
        }

        const float visualRangeSq = 2000f * 2000f;
        if (casterWhoAmI == Main.myPlayer || Vector2.DistanceSquared(local.Center, caster.Center) <= visualRangeSq)
        {
            var localMp = local.GetModPlayer<LucidSnapshotPlayer>();
            localMp.RealityVisualTimer = RealityVisualDuration;
            if (casterWhoAmI == Main.myPlayer)
            {
                localMp.RealityCooldown = RealityCooldownDuration;
                LucidMetaVisuals.Expose();
            }

            LucidRealityVisualSystem.TriggerRealityShutterClientFx(caster.Center);
        }
    }
}
