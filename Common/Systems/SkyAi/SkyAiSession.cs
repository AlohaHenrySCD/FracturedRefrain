using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Net.Sockets;

namespace FracturedRefrain.Common.Systems.SkyAi;

// Implemented by each local ModPlayer. Only op 3 is asynchronous: call CompleteLink after the last debit.
public interface ISkyAiPlayerHandler
{
    SkyAiKind Kind { get; }
    bool OnPrepare(SkyAiSession session) => true;
    bool OnBegin(SkyAiSession session);
    void OnEvent(SkyAiSession session, byte op, int a, int b);
    void OnEnd(SkyAiSession session, bool victory);
    void OnForceAbort(SkyAiSession session);
}

internal readonly record struct SkyAiEvent(SkyAiKind Kind, int Id, int Q, byte Op, int A, int B)
{
    internal bool Valid => (byte)Kind < 4 && Id > 0 && Q > 0 && Op switch
    {
        0 => Q == 1 && (uint)A < Main.maxNPCs && B is >= 0 and <= 120,
        1 => Q == 2 && (uint)A < Main.maxNPCs && B == 0,
        2 => Kind == SkyAiKind.DeepSeek && Q > 2 && A is >= 0 and <= 2 && B > 0,
        3 => Kind == SkyAiKind.ChatGPT && Q > 2 && A is >= 1 and <= 4 && B == 180,
        4 => Q > 1 && A is >= 0 and <= 2 && B == 0,
        _ => false
    };
}

internal sealed class SkyAiMember
{
    internal readonly ISocket Socket;
    internal int Q, EntryQ, Outside;
    internal uint SentAt;
    internal uint Wait => unchecked(Main.GameUpdateCount - SentAt);
    internal SkyAiEvent? Pending;
    internal bool EarlyAck;
    internal SkyAiMember(int index) => Socket = Main.netMode == NetmodeID.Server ? Netplay.Clients[index].Socket : null;
    internal bool Connected(int index) => Main.netMode != NetmodeID.Server || Socket == Netplay.Clients[index].Socket;
}

public sealed class SkyAiSession
{
    public SkyAiKind Kind { get; }
    public int Id { get; }
    public Point Center { get; }
    public int BossSlot { get; }
    public SkyAiBoss Boss { get; }
    public int Mode => (int)Boss.NPC.ai[0];
    public bool Recruiting => Mode == 1 && RecruitTicks > 0 && !Entering;
    public bool Fighting => Mode == 2;
    public int Attack { get => (int)Boss.NPC.ai[1]; internal set => Boss.NPC.ai[1] = value; }
    public int Tick { get => (int)Boss.NPC.ai[2]; set => Boss.NPC.ai[2] = value; }
    public int Target { get => (int)Boss.NPC.ai[3] - 1; internal set => Boss.NPC.ai[3] = value + 1; }
    public int AttackSeq { get; internal set; }
    public byte Stage { get; set; } = 1;
    public byte Pattern { get; set; }
    public Vector2 Aim { get; set; }
    public bool Locked { get; set; }
    public bool SecondPhase { get; internal set; }
    public bool WaitingForAck { get; internal set; }
    public int RecruitTicks => Mode == 1 ? Math.Max(0, 120 - Tick) : 0;
    public bool Valid => Boss.NPC.active && Main.npc[BossSlot] == Boss.NPC && Boss.NPC.ModNPC == Boss &&
        SkyAiEncounterSystem.Get(Kind) == this && SkyAiWorldSystem.InSky;
    public Vector2 At(int u, int v) => SkyAiLayout.World(Center, u, v);
    public bool Inside(Vector2 position) => SkyAiLayout.Arena(Center).Contains(position.ToTileCoordinates());
    internal readonly byte[] Bits = new byte[32];
    // Authority only. A departed slot cannot restart its sequence at Q=1 in this encounter.
    private readonly byte[] RefusedOrLeftMask = new byte[32];
    internal bool RefusedOrLeft(int index) => (RefusedOrLeftMask[index >> 3] & (1 << (index & 7))) != 0;
    internal readonly SkyAiMember[] Players = new SkyAiMember[Main.maxPlayers];
    internal bool Entering, PhasePending;
    internal int Count;

    internal SkyAiSession(SkyAiBoss boss, int id, Point c)
    {
        Boss = boss;
        BossSlot = boss.NPC.whoAmI;
        Kind = boss.Kind;
        Center = c;
        Id = id;
    }

    public bool Contains(int index) => (uint)index < Main.maxPlayers && (Bits[index >> 3] & (1 << (index & 7))) != 0;
    public IEnumerable<Player> Members
    {
        get
        {
            for (int i = 0; i < Main.maxPlayers; i++)
                if (Contains(i))
                    yield return Main.player[i];
        }
    }

    internal void SetMember(int index, bool present)
    {
        if (present == Contains(index))
            return;
        if (!present)
            RefusedOrLeftMask[index >> 3] |= (byte)(1 << (index & 7));
        Bits[index >> 3] ^= (byte)(1 << (index & 7));
        Players[index] = present ? new(index) : null;
        Count += present ? 1 : -1;
        Sync();
    }

    internal void UpdateWaiting()
    {
        bool waiting = Array.Exists(Players, m => m?.Pending != null);
        if (WaitingForAck == waiting)
            return;
        WaitingForAck = waiting;
        Sync();
    }

    public void Sync()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Boss.NPC.netUpdate = true;
    }

    public void NextAttack(int attack)
    {
        if (!Valid || !Fighting || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (PhasePending)
        {
            SecondPhase = true;
            Stage = 2;
        }
        Attack = attack;
        Tick = 0;
        AttackSeq++;
        Boss.OnAttackStart();
        int previous = Target;
        for (int i = 1; i <= Main.maxPlayers; i++)
        {
            int slot = (previous + i) % Main.maxPlayers;
            if (!SkyAiEncounterSystem.IsMember(slot, Kind, Id))
                continue;
            Target = slot;
            Aim = Main.player[slot].Center;
            Boss.NPC.target = slot;
            break;
        }
        Sync();
    }
}
