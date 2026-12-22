using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems.SkyAi.Arcade;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Net.Sockets;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiWorldSystem;

namespace FracturedRefrain.Common.Systems.SkyAi;

public sealed class SkyAiEncounterSystem : ModSystem
{
    private static readonly SkyAiSession[] Sessions = new SkyAiSession[4];
    private static readonly ISocket[] Connections = new ISocket[Main.maxPlayers];
    private static readonly uint[] NextRequest = new uint[Main.maxPlayers];
    private static int lastId;

    public static SkyAiSession Get(SkyAiKind kind) => (byte)kind < 4 ? Sessions[(int)kind] : null;
    internal static bool Online(Player p) => (uint)p.whoAmI < Main.maxPlayers && p.active &&
        (Main.netMode != NetmodeID.Server || Netplay.Clients[p.whoAmI].State == 10);
    internal static bool Alive(Player p) => Online(p) && !p.dead && !p.ghost;

    public static bool IsMember(int index, SkyAiKind kind, int encounterId)
    {
        SkyAiSession s = Get(kind);
        return s != null && s.Id == encounterId && s.Valid && s.Contains(index) && Alive(Main.player[index]) &&
            (Main.netMode == NetmodeID.MultiplayerClient ? index != Main.myPlayer || local == s :
                s.Players[index].Connected(index));
    }

    public static bool TryGetSession(Player player, out SkyAiSession session)
    {
        foreach (SkyAiSession s in Sessions)
            if (s != null && IsMember(player.whoAmI, s.Kind, s.Id))
            {
                session = s;
                return true;
            }
        session = null;
        return false;
    }

    internal static SkyAiSession Snapshot(SkyAiBoss boss, int id)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || id <= 0 || !TryGetCenter(boss.Kind, out Point c))
            return null;
        SkyAiSession s = Get(boss.Kind);
        if (s != null && s.Id > id)
            return null;
        if (s == null || s.Id != id || s.Boss != boss)
            Sessions[(int)boss.Kind] = s = new(boss, id, c);
        return s;
    }

    public static bool TryChallenge(Player player, SkyAiKind kind, byte source, int observedId)
    {
        if (source > 1 || observedId < 0 || !TryGetCenter(kind, out Point c) || !Alive(player) ||
            player.CCed || player.noItems || player.creativeGodMode || TryGetSession(player, out _))
            return false;
        int index = player.whoAmI;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (index != Main.myPlayer)
                return false;
            SkyAiPackets.Challenge(kind, source, observedId);
            return true;
        }
        ISocket socket = Main.netMode == NetmodeID.Server ? Netplay.Clients[index].Socket : null;
        if (Connections[index] == socket && NextRequest[index] != 0 && unchecked((int)(Main.GameUpdateCount - NextRequest[index])) < 0)
            return false;
        Connections[index] = socket;
        NextRequest[index] = Main.GameUpdateCount + 20;
        SkyAiSession s = Get(kind);
        if ((s?.Id ?? 0) != observedId ||
            s != null && (!s.Valid || !s.Recruiting || s.Contains(index) || s.RefusedOrLeft(index)))
            return false;

        NPC guard = s?.Boss.NPC;
        if (s == null)
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.type == BossType(kind) && npc.ModNPC is SkyAiBoss boss && boss.Kind == kind && npc.ai[0] == 0)
                {
                    guard = npc;
                    break;
                }
        if (guard == null || guard.type != BossType(kind) || guard.DistanceSQ(SkyAiLayout.World(c, -5, 37)) > 4 ||
            source == 1 && !IntactCore(kind, c))
            return false;
        Vector2 origin = source == 1 ? SkyAiLayout.World(c, 0, 38) : guard.Center;
        if (!(player.DistanceSQ(origin) <= 128 * 128))
            return false;

        if (s == null)
        {
            // Never reuse an encounter number within one world run.
            if (lastId == int.MaxValue)
                return false;
            SkyAiBoss boss = Spawn(kind, c, true);
            if (boss == null)
                return false;
            Sessions[(int)kind] = s = new(boss, ++lastId, c);
            s.SetMember(index, true);
            boss.Begin(s);
            Remove(guard);
        }
        else
            s.SetMember(index, true);

        // Include the roster and Claude's deck before requesting local preparation.
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, s.BossSlot);
        Issue(s, index, 0, s.BossSlot, s.RecruitTicks);
        return true;
    }

    public static bool SendEvent(Player player, byte op, int a, int b)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || op is not (2 or 3) ||
            !TryGetSession(player, out SkyAiSession s) || !s.Fighting || op == 2 && !s.Inside(player.Center))
            return false;
        return Issue(s, player.whoAmI, op, a, b);
    }

    private static bool Issue(SkyAiSession s, int i, byte op, int a, int b)
    {
        SkyAiMember m = s.Players[i];
        if (m == null || !m.Connected(i) || m.Pending != null && op != 4)
            return false;
        SkyAiEvent e = new(s.Kind, s.Id, m.Q + 1, op, a, b);
        if (!e.Valid)
            return false;
        m.Q = e.Q;
        if (op == 1)
            m.EntryQ = e.Q;
        if (op is 0 or 1 or 3)
        {
            m.Pending = e;
            m.SentAt = Main.GameUpdateCount;
            m.EarlyAck = false;
            s.UpdateWaiting();
        }
        SkyAiPackets.Send(i, e);
        return true;
    }

    internal static void Acknowledge(int i, SkyAiKind kind, int id, int q, byte result)
    {
        SkyAiSession s = Get(kind);
        if (Main.netMode == NetmodeID.MultiplayerClient || s == null || !s.Valid || s.Id != id ||
            q <= 0 || result > 3 || !s.Contains(i) || !Online(Main.player[i]))
            return;
        SkyAiMember m = s.Players[i];
        if (!m.Connected(i))
            return;
        if (result == 3)
        {
            if (m.EntryQ == q)
                Drop(s, i, false);
            return;
        }
        if (m.Pending is not SkyAiEvent e || e.Q != q || result == 2 && e.Op == 3)
            return;
        if (result == 1 || !Alive(Main.player[i]))
        {
            // A death claim never clears an unpaid link until vanilla has confirmed death.
            if (Main.player[i].dead)
                Drop(s, i, true);
            return;
        }
        if (result == 2)
        {
            Drop(s, i, false);
            return;
        }
        if (e.Op == 3 && m.Wait < 180)
        {
            m.EarlyAck = true;
            return;
        }
        m.Pending = null;
        s.UpdateWaiting();
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.Server)
            UpdateLocal();
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            foreach (SkyAiSession s in Sessions)
                if (s != null && !s.Valid)
                    Sessions[(int)s.Kind] = null;
            return;
        }
        foreach (SkyAiSession s in Sessions)
        {
            if (s == null)
                continue;
            if (!s.Valid)
            {
                Finish(s, false);
                continue;
            }
            for (int i = 0; i < Main.maxPlayers && s.Valid; i++)
            {
                if (s.Contains(i))
                    UpdateMember(s, i);
            }
            if (!s.Valid || s.Fighting)
                continue;
            if (s.RecruitTicks > 0)
                s.Tick++;
            if (s.RecruitTicks > 0 || s.WaitingForAck)
                continue;
            if (!s.Entering)
            {
                s.Entering = true;
                for (int i = 0; i < Main.maxPlayers && s.Valid; i++)
                    if (s.Contains(i))
                        Issue(s, i, 1, s.BossSlot, 0);
            }
            if (s.Valid && !s.WaitingForAck)
            {
                s.Boss.StartCombat(s);
                // Send mode 2 before the first projectile or hit event can be observed.
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, s.BossSlot);
            }
        }
    }

    private static void UpdateMember(SkyAiSession s, int i)
    {
        Player p = Main.player[i];
        SkyAiMember m = s.Players[i];
        if (!m.Connected(i) || !Online(p))
        {
            Drop(s, i, false);
            return;
        }
        m.Outside = s.Inside(p.Center) ? 0 : m.Outside + 1;
        if (!Alive(p) || p.creativeGodMode || m.Outside >= 90 || !SkyAiLayout.Protection(s.Center).Contains(p.Center.ToTileCoordinates()))
        {
            Drop(s, i, p.dead);
            return;
        }
        if (m.Pending is not SkyAiEvent e)
            return;
        if (m.Wait >= (e.Op == 3 ? 420 : 240))
            Drop(s, i, false);
        else if (m.EarlyAck && m.Wait >= 180)
            Acknowledge(i, s.Kind, s.Id, e.Q, 0);
        else if (m.Wait > 0 && m.Wait % 60 == 0)
            SkyAiPackets.Send(i, e);
    }

    internal static void Leave(Player player)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        foreach (SkyAiSession s in Sessions)
            if (s != null && s.Contains(player.whoAmI))
                Drop(s, player.whoAmI, player.dead);
    }

    private static void Drop(SkyAiSession s, int i, bool dead)
    {
        if (!dead && s.Players[i].Pending?.Op == 3)
        {
            Finish(s, false);
            return;
        }
        if (Online(Main.player[i]) && s.Players[i].Connected(i))
            Issue(s, i, 4, 2, 0);
        s.SetMember(i, false);
        s.UpdateWaiting();
        if (s.Count == 0)
            Finish(s, false);
    }

    public static void Finish(SkyAiSession s, bool victory)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || s == null || Get(s.Kind) != s ||
            victory && !s.Boss.MayFinish(s))
            return;
        NPC npc = s.Boss.NPC;
        bool ownsSlot = Main.npc[s.BossSlot] == npc && npc.ModNPC == s.Boss;
        if (ownsSlot)
        {
            npc.ai[0] = 3;
            npc.dontTakeDamage = true;
        }
        Sessions[(int)s.Kind] = null;
        if (victory)
            Defeat(s.Kind);
        s.Boss.End(s, victory);
        ClearProjectiles(s);
        for (int i = 0; i < Main.maxPlayers; i++)
            if (s.Contains(i))
            {
                if (Online(Main.player[i]))
                    Issue(s, i, 4, victory ? 1 : 0, 0);
                s.SetMember(i, false);
            }
        if (ownsSlot && npc.active)
            Remove(npc);
    }

    public static void ClearProjectiles(SkyAiSession s)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is SkyAiProjectile proj && proj.EncounterId == s.Id && proj.BossSlot == s.BossSlot)
                p.Kill();
    }

    public override bool HijackGetData(ref byte messageType, ref BinaryReader reader, int playerNumber)
    {
        if (messageType != MessageID.DamageNPC || Main.netMode != NetmodeID.Server || !InSky)
            return false;
        Stream stream = reader.BaseStream;
        long start = stream.Position;
        int slot;
        SkyAiBoss boss;
        try
        {
            // MessageBuffer may contain subsequent packets. The length includes the header and ID.
            if (start < 3)
                return true;
            stream.Position = start - 3;
            int bytes = reader.ReadUInt16();
            long end = start - 3 + bytes;
            if (bytes < 5 || end > stream.Length)
                return true;
            stream.Position = start;
            slot = reader.ReadInt16();
            if ((uint)slot >= Main.maxNPCs)
                return true;
            if (Main.npc[slot].ModNPC is not SkyAiBoss target)
                return false;
            boss = target;
            if (!ValidStrike(reader, end))
                return true;
        }
        catch (EndOfStreamException) { return true; }
        finally { stream.Position = start; }

        if (!boss.Allows(playerNumber))
        {
            if ((uint)playerNumber < Main.maxPlayers && Online(Main.player[playerNumber]))
                NetMessage.SendData(MessageID.SyncNPC, playerNumber, -1, null, slot);
            return true;
        }
        return false;
    }

    private static bool ValidStrike(BinaryReader reader, long end)
    {
        // Reserve direction, knockback and flags before decoding the three 7-bit integers.
        long tail = end - 6;
        if (ReadStrikeInt(reader, tail) <= 0 || ReadStrikeInt(reader, tail) <= 0 ||
            (uint)ReadStrikeInt(reader, tail) >= DamageClassLoader.DamageClassCount ||
            reader.BaseStream.Position != tail)
            return false;
        int direction = reader.ReadSByte();
        float knockback = reader.ReadSingle();
        byte flags = reader.ReadByte();
        return direction is >= -1 and <= 1 && float.IsFinite(knockback) && knockback >= 0 && (flags & ~7) == 0;
    }

    // Only canonical nonnegative Int32 values are valid here. Negative strikes are server-only.
    private static int ReadStrikeInt(BinaryReader reader, long limit)
    {
        int value = 0;
        for (int shift = 0; shift <= 28 && reader.BaseStream.Position < limit; shift += 7)
        {
            byte part = reader.ReadByte();
            if (shift == 28 && part > 7)
                return -1;
            value |= (part & 127) << shift;
            if (part < 128)
                return shift > 0 && part == 0 ? -1 : value;
        }
        return -1;
    }

    // A single local player can bind to one encounter. Spectator snapshots never activate effects.
    private static SkyAiSession local;
    private static ISkyAiPlayerHandler handler;
    private static SkyAiEvent? preparing, entry, link;
    // Only prepare, entry and four links require receipts (Q = 1..6).
    private static readonly SkyAiEvent?[] Confirmed = new SkyAiEvent?[7];
    private static readonly Queue<SkyAiEvent> Effects = new();
    private static int prepareAge, sequence, collision, segment;
    private static readonly int[] Ended = new int[4];
    private static bool outside;
    public static SkyAiSession LocalSession => entry != null ? local : null;

    internal static void Receive(SkyAiEvent e)
    {
        if (Main.netMode == NetmodeID.Server || !InSky || !e.Valid)
            return;
        if (e.Id <= Ended[(int)e.Kind])
        {
            // Local abort can also race entry after preparation was acknowledged.
            if (e.Op is 0 or 1)
                SkyAiPackets.Ack(e, 2);
            return;
        }
        if (e.Q < Confirmed.Length && Confirmed[e.Q] == e)
        {
            SkyAiPackets.Ack(e, 0);
            return;
        }
        if (e.Op == 0)
        {
            if (local == null && preparing == null)
            {
                preparing = e;
                prepareAge = 0;
                Prepare(e);
            }
            return;
        }
        if (e.Op == 4 && preparing is SkyAiEvent pending && pending.Id == e.Id && pending.Kind == e.Kind && e.Q == 2)
        {
            Ended[(int)e.Kind] = e.Id;
            preparing = null;
            return;
        }
        if (local == null || local.Kind != e.Kind || local.Id != e.Id || e.Q <= sequence)
            return;
        if (e.Op == 4)
        {
            ApplyEffects();
            if (local != null)
                EndLocal(e.A == 1, e.A == 2);
            return;
        }
        if (e.Q != sequence + 1 || !local.Valid || !local.Contains(Main.myPlayer))
            return;
        if (e.Op == 1)
        {
            if (entry != null || e.A != local.BossSlot || local.Mode != 1)
                return;
            if (!Alive(Main.LocalPlayer) || Main.LocalPlayer.creativeGodMode || !handler.OnBegin(local))
            {
                EndLocal(false, true);
                SkyAiPackets.Ack(e, 2);
                return;
            }
            entry = e;
            sequence = e.Q;
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.Common.SkyAi.Start", local.Boss.NPC.TypeName), Color.Gold);
            Confirm(e);
            return;
        }
        if (entry == null || !local.Fighting || !Alive(Main.LocalPlayer))
            return;
        if (e.Op == 2 && e.B > collision)
            collision = e.B;
        else if (e.Op == 3 && link == null && e.A == segment + 1)
        {
            segment = e.A;
            link = e;
        }
        else
            return;
        sequence = e.Q;
        Effects.Enqueue(e);
    }

    private static void ApplyEffects()
    {
        while (local != null && Alive(Main.LocalPlayer) && Effects.TryDequeue(out SkyAiEvent e))
            handler.OnEvent(local, e.Op, e.A, e.B);
    }

    private static void Prepare(SkyAiEvent e)
    {
        SkyAiSession s = Get(e.Kind);
        if (s == null || s.Id != e.Id || !s.Valid || s.Mode != 1 || s.BossSlot != e.A || !s.Contains(Main.myPlayer))
            return;
        preparing = null;
        Player p = Main.LocalPlayer;
        foreach (ModPlayer modPlayer in p.ModPlayers)
            if (modPlayer is ISkyAiPlayerHandler h && h.Kind == e.Kind)
            {
                handler = h;
                break;
            }
        local = s;
        if (!Alive(p) || p.creativeGodMode || handler == null || !handler.OnPrepare(s))
        {
            EndLocal(false, true);
            SkyAiPackets.Ack(e, 2);
            return;
        }
        sequence = 1;
        Confirm(e);
        ModContent.GetInstance<SkyAiArcadeSystem>()?.Prepare(s);
    }

    private static void Confirm(SkyAiEvent e)
    {
        if (e.Q < Confirmed.Length)
            Confirmed[e.Q] = e;
        SkyAiPackets.Ack(e, 0);
    }

    public static void CompleteLink(SkyAiSession s)
    {
        if (s == null || s != local || link is not SkyAiEvent e)
            return;
        link = null;
        if (Alive(Main.LocalPlayer))
            Confirm(e);
        else
            SkyAiPackets.Ack(e, 1);
    }

    private static void UpdateLocal()
    {
        if (preparing is SkyAiEvent e)
        {
            if (++prepareAge >= 120)
            {
                preparing = null;
                Ended[(int)e.Kind] = e.Id;
                SkyAiPackets.Ack(e, 2);
            }
            else
                Prepare(e);
        }
        if (local == null)
            return;
        Player p = Main.LocalPlayer;
        if (!local.Valid || !local.Contains(Main.myPlayer) || !Alive(p) || p.creativeGodMode)
        {
            AbortLocal();
            return;
        }
        ApplyEffects();
        if (local == null)
            return;
        bool nowOutside = !local.Inside(p.Center);
        if (nowOutside && !outside)
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.Common.SkyAi.Outside"), Color.Orange);
        outside = nowOutside;
    }

    public static void AbortLocal()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        preparing = null;
        if (local == null)
            return;
        SkyAiEvent? abort = entry;
        SkyAiEvent? debt = link;
        EndLocal(false, true);
        if (Main.LocalPlayer.dead)
        {
            if (debt.HasValue)
                SkyAiPackets.Ack(debt.Value, 1);
        }
        else if (abort.HasValue)
            SkyAiPackets.Ack(abort.Value, 3);
    }

    private static void EndLocal(bool victory, bool abort)
    {
        SkyAiSession s = local;
        ISkyAiPlayerHandler h = handler;
        Ended[(int)s.Kind] = s.Id;
        local = null;
        handler = null;
        entry = link = null;
        Array.Clear(Confirmed);
        Effects.Clear();
        sequence = collision = segment = 0;
        outside = false;
        if (abort)
            h?.OnForceAbort(s);
        else
            h?.OnEnd(s, victory);
        ModContent.GetInstance<SkyAiArcadeSystem>()?.Finish(s, victory);
    }

    public override void PreSaveAndQuit() => AbortLocal();
    public override void OnWorldUnload() => Reset();
    public override void ClearWorld() => Reset();
    public override void Unload() => Reset();

    private static void Reset()
    {
        AbortLocal();
        foreach (SkyAiSession s in Sessions)
            if (s != null && Main.netMode != NetmodeID.MultiplayerClient)
                s.Boss.End(s, false);
        Array.Clear(Sessions);
        Array.Clear(Connections);
        Array.Clear(NextRequest);
        Array.Clear(Ended);
        lastId = 0;
    }
}
