using System;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Items.Materials;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Net.Sockets;
using static FracturedRefrain.Common.Systems.SkyAi.GlitchKing.GlitchAltarLayout;

namespace FracturedRefrain.Common.Systems.SkyAi.GlitchKing;

internal enum AltarOp : byte { Reserve, Paid, Cancel }
internal enum AltarReply : byte { Grant, Reject, Accepted, Placed, Summoned }

public sealed class GlitchAltarSystem : ModSystem
{
    private const byte Full = 15;
    private static bool ownsData, recorded;
    private static Point savedCenter;
    internal static bool HasLegacyAltar => recorded && !Legal(savedCenter);
    private static int bossType, retryDelay;
    public static bool AltarBuilt { get; private set; }
    public static Point AltarCenter { get; private set; }
    public static bool DownedGlitchKing { get; private set; }
    public static byte PlacedOrbMask { get; private set; }
    public static int RitualTicks { get; private set; }
    // NPC slot and arena center (tiles). Invoked on the authority and each connected client.
    public static event Action<int, Point> OnBossSpawned;

    // Old shrines still need tile protection, world sync and their deposited orbs.
    internal static bool EncounterEnabled => false;
    private static bool SitePresent => AltarBuilt && SkyAiWorldSystem.InSky;
    private static bool Active => EncounterEnabled && SitePresent;
    private static bool BossAlive => bossType > 0 && NPC.AnyNPCs(bossType);
    private static Vector2 Origin => SkyAiLayout.World(AltarCenter, 0, 49);
    public static Rectangle ArenaTileBounds => Active ? Arena(AltarCenter) : Rectangle.Empty;
    public static Rectangle ArenaWorldBounds
    {
        get
        {
            Rectangle a = ArenaTileBounds;
            return new(a.X * 16, a.Y * 16, a.Width * 16, a.Height * 16);
        }
    }
    public static bool IsInArena(Vector2 worldPos)
    {
        Rectangle a = ArenaWorldBounds;
        return worldPos.X >= a.Left && worldPos.X < a.Right && worldPos.Y >= a.Top && worldPos.Y < a.Bottom;
    }
    public static bool IsInProtection(int tileX, int tileY) => SitePresent && Protection(AltarCenter).Contains(tileX, tileY);

    internal static bool OwnsTile(int x, int y, ushort type) => IsInProtection(x, y) &&
        Plan.TryGetValue(new(x - AltarCenter.X, y - AltarCenter.Y), out var cell) && type == TypeFor(cell.Part);

    internal static bool OwnsWall(int x, int y, ushort type)
    {
        if (!IsInProtection(x, y))
            return false;
        Point p = new(x - AltarCenter.X, y - AltarCenter.Y);
        return Screen(p) ? type == ScreenType : type == ArcadeWall.CasingType && Plan.ContainsKey(p);
    }

    public static void RegisterBossType(int npcType) => bossType = npcType;

    public static void MarkDowned()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Active || DownedGlitchKing)
            return;
        DownedGlitchKing = true;
        SyncWorld();
    }

    public override void Unload()
    {
        bossType = 0;
        OnBossSpawned = null;
    }

    internal static void ResetSite()
    {
        recorded = AltarBuilt = false;
        savedCenter = AltarCenter = default;
    }

    public override void ClearWorld()
    {
        ownsData = recorded = AltarBuilt = DownedGlitchKing = false;
        savedCenter = AltarCenter = default;
        PlacedOrbMask = 0;
        RitualTicks = retryDelay = 0;
        Array.Clear(Reservations);
        Array.Clear(Decisions);
        Array.Clear(Pending);
        Array.Clear(Connections);
        Array.Clear(LastIds);
    }

    public override void LoadWorldData(TagCompound tag)
    {
        if (!ShatteredFirmamentSystem.InFirmament)
            return;
        ownsData = true;
        recorded = tag.GetBool("GlitchAltarBuilt");
        savedCenter = new(tag.GetInt("GlitchAltarX"), tag.GetInt("GlitchAltarY"));
        PlacedOrbMask = (byte)(tag.GetByte("PlacedOrbMask") & Full);
        DownedGlitchKing = tag.GetBool("DownedGlitchKing");
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!ownsData)
            return;
        tag["GlitchAltarBuilt"] = recorded;
        tag["GlitchAltarX"] = savedCenter.X;
        tag["GlitchAltarY"] = savedCenter.Y;
        // The payment is only spent once a real NPC slot has been obtained.
        tag["PlacedOrbMask"] = RitualTicks > 0 ? Full : PlacedOrbMask;
        tag["DownedGlitchKing"] = DownedGlitchKing;
    }

    public override void NetSend(BinaryWriter writer)
    {
        bool built = SitePresent;
        writer.Write(built);
        writer.Write((short)(built ? AltarCenter.X : 0));
        writer.Write((short)(built ? AltarCenter.Y : 0));
        writer.Write(built ? PlacedOrbMask : (byte)0);
        writer.Write((byte)(built ? RitualTicks : 0));
        writer.Write(SkyAiWorldSystem.InSky && DownedGlitchKing);
    }

    public override void NetReceive(BinaryReader reader)
    {
        bool built = reader.ReadBoolean();
        Point c = new(reader.ReadInt16(), reader.ReadInt16());
        byte mask = reader.ReadByte(), ticks = reader.ReadByte();
        DownedGlitchKing = reader.ReadBoolean();
        AltarBuilt = built && Legal(c) && mask <= Full && ticks < 120 &&
            (ticks == 0 || (ticks < 90 ? mask == Full : mask == 0));
        AltarCenter = AltarBuilt ? c : default;
        PlacedOrbMask = AltarBuilt ? mask : (byte)0;
        bool crossed = RitualTicks is > 0 and < 90 && ticks == 90;
        RitualTicks = AltarBuilt && EncounterEnabled ? ticks : 0;
        if (crossed && Active && Main.netMode == NetmodeID.MultiplayerClient)
            RitualEffects();
    }

    internal static void EnsureAltarSite()
    {
        if (!SkyAiWorldSystem.InSky || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        ownsData = true;
        bool builtNow = false;
        if (!recorded)
        {
            if (!FindTraces(out savedCenter) && EncounterEnabled)
                foreach (Point c in Candidates())
                    if (TryBuild(c))
                    {
                        savedCenter = c;
                        builtNow = true;
                        break;
                    }
            recorded = savedCenter != default;
            if (!recorded && !EncounterEnabled)
                return;
        }
        AltarBuilt = recorded && Legal(savedCenter) && Separated(savedCenter);
        AltarCenter = AltarBuilt ? savedCenter : default;
        if (!AltarBuilt)
        {
            ModContent.GetInstance<GlitchAltarSystem>().Mod.Logger.Warn(
                $"Glitch altar unavailable at {savedCenter}. Preserving existing structures and records.");
            return;
        }
        if (Main.netMode != NetmodeID.Server || !Main.player.Take(Main.maxPlayers).Any(p => p != null && SkyAiEncounterSystem.Online(p)))
            return;
        // SendTileSquare also reframes the region. Leave existing player furniture alone.
        if (builtNow)
        {
            Rectangle b = Building(AltarCenter);
            for (int x = b.Left; x < b.Right; x += 48)
            for (int y = b.Top; y < b.Bottom; y += 48)
                NetMessage.SendTileSquare(-1, x, y, Math.Min(48, b.Right - x), Math.Min(48, b.Bottom - y));
        }
        SyncWorld();
    }

    private static void SyncWorld()
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    internal static int OrbType(int index) => index switch
    {
        0 => ModContent.ItemType<FireOrb>(),
        1 => ModContent.ItemType<WaterOrb>(),
        2 => ModContent.ItemType<LightOrb>(),
        3 => ModContent.ItemType<DarkOrb>(),
        _ => 0
    };

    private static string Text(string key, string english, string chinese)
    {
        string path = "Mods.FracturedRefrain.Common.SkyAi.GlitchAltar." + key;
        return Language.Exists(path) ? Language.GetTextValue(path) :
            GameCulture.FromCultureName(GameCulture.CultureName.Chinese).IsActive ? chinese : english;
    }

    private static bool InReach(Player p) => Active && SkyAiEncounterSystem.Alive(p) && !p.noItems && !p.CCed &&
        p.DistanceSQ(Origin) <= 160 * 160 && Intact(AltarCenter);

    private static bool Available(int orb) => bossType > 0 && bossType < NPCLoader.NPCCount &&
        RitualTicks == 0 && !BossAlive && (PlacedOrbMask & (1 << orb)) == 0;

    internal static bool Connected => Main.netMode == NetmodeID.MultiplayerClient && !Main.gameMenu &&
        !Netplay.Disconnect && Netplay.Connection is { IsActive: true, State: 10 } connection &&
        connection.Socket?.IsConnected() == true;

    private static int Candidate(Item item)
    {
        if (!item.IsAir && item.stack <= item.maxStack)
            for (int i = 0; i < 4; i++)
                if (item.type == OrbType(i) && (PlacedOrbMask & (1 << i)) == 0 && Pending[i] == null &&
                    !Main.LocalPlayer.GetModPlayer<SkyAiGlitchPlayer>().RefundDue(i))
                    return i;
        return -1;
    }

    internal static bool Interact(int x, int y)
    {
        if (Main.netMode == NetmodeID.Server || !Active || Math.Abs(x - AltarCenter.X) > 2 ||
            y < AltarCenter.Y + 48 || y > AltarCenter.Y + 50)
            return false;
        Player p = Main.LocalPlayer;
        if (!InReach(p))
            return false;
        if (RitualTicks != 0 || BossAlive || PlacedOrbMask == Full || bossType <= 0 || bossType >= NPCLoader.NPCCount)
        {
            Main.NewText(Text("Busy", "The altar is resonating…", "祭坛正在共鸣……"), Color.HotPink);
            return true;
        }

        // Slot 58 mirrors the mouse cursor and is overwritten every frame. Only debit real inventory slots.
        int slot = p.selectedItem;
        int orb = (uint)slot < 50 ? Candidate(p.inventory[slot]) : -1;
        if (orb < 0)
            for (slot = 0; slot < 50; slot++)
                if ((orb = Candidate(p.inventory[slot])) >= 0)
                    break;
        if (orb < 0)
        {
            Main.NewText(Text("Missing", "Bring an orb for an empty socket.", "背包中没有可镶嵌的宝珠。"), Color.LightCyan);
            return true;
        }
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            Consume(p, slot);
            Place((byte)orb);
            return true;
        }
        if (!Connected || nextId == int.MaxValue)
            return false;
        Payment payment = new(p.whoAmI, (byte)slot, (ushort)p.inventory[slot].stack, ++nextId);
        Pending[orb] = payment;
        // The owner may have just moved the stack. Order the native slot update before the request.
        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, slot);
        payment.Send(AltarOp.Reserve, (byte)orb);
        return true;
    }

    private static void Consume(Player p, int slot)
    {
        Item item = p.inventory[slot];
        if (--item.stack == 0)
            item.TurnToAir();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, p.whoAmI, slot);
        Recipe.FindRecipes(canDelayCheck: true);
    }

    // Each orb has one exclusive reservation, bound to the connection, slot, stack and request.
    // The owner is the only peer that subtracts. A retry never runs Consume twice.
    private sealed class Payment(int owner, byte slot, ushort stack, int id)
    {
        internal readonly int Owner = owner, Id = id;
        internal readonly byte Slot = slot;
        internal readonly ushort Stack = stack;
        internal readonly ISocket Socket = Main.netMode == NetmodeID.Server ? Netplay.Clients[owner].Socket : Netplay.Connection.Socket;
        internal readonly uint Started = Main.GameUpdateCount;
        internal Item Debit;
        internal uint PaidAt;
        internal AltarReply Result;
        internal bool Same(ISocket socket, byte slot, ushort stack, int id) =>
            Socket == socket && Slot == slot && Stack == stack && Id == id;
        internal bool Matches(Item item, int orb) => item.type == OrbType(orb) && item.stack == Stack && Stack <= item.maxStack;
        internal void Send(AltarOp op, byte orb) => SkyAiPackets.Altar(op, orb, Slot, Stack, Id);
    }

    private static int nextId;
    private static readonly Payment[] Reservations = new Payment[4], Pending = new Payment[4];
    // The client cannot reserve this kind again until it has consumed the terminal reply.
    // A single decision per player and kind is sufficient even with four concurrent debits.
    private static readonly Payment[,] Decisions = new Payment[Main.maxPlayers, 4];
    private static readonly ISocket[] Connections = new ISocket[Main.maxPlayers];
    private static readonly int[] LastIds = new int[Main.maxPlayers];

    private static void Decide(Payment request, byte orb, AltarReply result)
    {
        request.Result = result;
        Decisions[request.Owner, orb] = request;
        SkyAiPackets.Reply(request.Owner, result, orb, request.Id);
    }

    internal static void Request(int sender, AltarOp op, byte orb, byte slot, ushort stack, int id)
    {
        if (!Active || Main.netMode != NetmodeID.Server || (uint)sender >= Main.maxPlayers || orb >= 4 || slot >= 50 ||
            stack == 0 || stack > Item.CommonMaxStack || id <= 0 || (byte)op > (byte)AltarOp.Cancel)
            return;
        Player p = Main.player[sender];
        if (!SkyAiEncounterSystem.Online(p) || Netplay.Clients[sender].PendingTermination ||
            !Netplay.Clients[sender].IsConnected())
            return;
        ISocket socket = Netplay.Clients[sender].Socket;
        if (Decisions[sender, orb] is Payment decided && decided.Same(socket, slot, stack, id))
        {
            SkyAiPackets.Reply(sender, decided.Result, orb, id);
            return;
        }
        Payment r = Reservations[orb];
        Item item = p.inventory[slot];
        if (op == AltarOp.Reserve)
        {
            if (Connections[sender] == socket && id <= LastIds[sender])
                return;
            Connections[sender] = socket;
            LastIds[sender] = id;
            Payment request = new(sender, slot, stack, id);
            if (r != null || !InReach(p) || !Available(orb) || !request.Matches(item, orb))
            {
                Decide(request, orb, AltarReply.Reject);
                return;
            }
            Reservations[orb] = request;
            SkyAiPackets.Reply(sender, AltarReply.Grant, orb, id);
            return;
        }
        if (r == null || r.Owner != sender || !r.Same(socket, slot, stack, id))
            return;
        Reservations[orb] = null;
        if (op == AltarOp.Cancel)
            return;
        // SyncEquipment precedes Paid on the same ordered stream. Verify the actual one-item decrease.
        bool debited = stack == 1 ? item.IsAir : item.type == OrbType(orb) && item.stack == stack - 1;
        if (!debited || !InReach(p) || !Available(orb))
        {
            Decide(r, orb, AltarReply.Reject);
            return;
        }
        Place(orb);
        Decide(r, orb, AltarReply.Accepted);
    }

    internal static void Receive(AltarReply op, byte orb, int id)
    {
        if (!Active || Main.netMode != NetmodeID.MultiplayerClient)
            return;
        if (op == AltarReply.Summoned)
        {
            if (orb == 0 && (uint)id < Main.maxNPCs && Active && bossType > 0 &&
                Main.npc[id].active && Main.npc[id].type == bossType)
                OnBossSummoned(id);
            return;
        }
        if (orb >= 4)
            return;
        if (op == AltarReply.Placed)
        {
            if (id == 0 && Active && (PlacedOrbMask & (1 << orb)) != 0)
                PlacementEffects(orb);
            return;
        }
        Payment payment = Pending[orb];
        if (payment == null || id != payment.Id || payment.Owner != Main.myPlayer ||
            payment.Socket != Netplay.Connection.Socket)
            return;
        Player p = Main.LocalPlayer;
        if (op == AltarReply.Reject)
        {
            Pending[orb] = null;
            if (payment.Debit != null)
                p.GetModPlayer<SkyAiGlitchPlayer>().RefundRejected(orb, payment.Slot, payment.Debit);
        }
        else if (op == AltarReply.Accepted && payment.Debit != null)
            Pending[orb] = null;
        else if (op == AltarReply.Grant && payment.Debit == null && Connected)
        {
            Item item = p.inventory[payment.Slot];
            if (!InReach(p) || !Available(orb) || !payment.Matches(item, orb) ||
                unchecked(Main.GameUpdateCount - payment.Started) > 240)
            {
                payment.Send(AltarOp.Cancel, orb);
                Pending[orb] = null;
                return;
            }
            payment.Debit = item.Clone();
            payment.Debit.stack = 1;
            Consume(p, payment.Slot);
            payment.PaidAt = Main.GameUpdateCount;
            payment.Send(AltarOp.Paid, orb);
        }
    }

    private static void UpdatePayments()
    {
        for (int i = 0; i < 4; i++)
        {
            if (Pending[i] is Payment payment && Connected && payment.Socket == Netplay.Connection.Socket)
            {
                if (payment.Debit != null && unchecked(Main.GameUpdateCount - payment.PaidAt) >= 120)
                {
                    payment.PaidAt = Main.GameUpdateCount;
                    payment.Send(AltarOp.Paid, (byte)i);
                }
                else if (payment.Debit == null && unchecked(Main.GameUpdateCount - payment.Started) > 240)
                {
                    payment.Send(AltarOp.Cancel, (byte)i);
                    Pending[i] = null;
                }
            }
            if (Main.netMode != NetmodeID.Server || Reservations[i] is not Payment r)
                continue;
            if (Netplay.Clients[r.Owner].Socket != r.Socket || !SkyAiEncounterSystem.Online(Main.player[r.Owner]))
                Reservations[i] = null;
            else if (unchecked(Main.GameUpdateCount - r.Started) > 600)
            {
                Reservations[i] = null;
                Decide(r, (byte)i, AltarReply.Reject);
            }
        }
    }

    private static void Place(byte orb)
    {
        PlacedOrbMask |= (byte)(1 << orb);
        if (PlacedOrbMask == Full)
            RitualTicks = 1;
        SyncWorld();
        if (Main.netMode == NetmodeID.Server)
            SkyAiPackets.Reply(-1, AltarReply.Placed, orb, 0);
        else
            PlacementEffects(orb);
    }

    public override void PostUpdateEverything()
    {
        if (!Active || Main.gameMenu && Main.netMode != NetmodeID.Server)
            return;
        UpdatePayments();
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (RitualTicks is > 0 and < 119)
                RitualTicks++;
        }
        else if (RitualTicks == 0)
        {
            if (retryDelay > 0)
                retryDelay--;
            // Resume interrupted payments only when someone returns to the arena.
            if (PlacedOrbMask == Full && retryDelay == 0 && bossType > 0 && bossType < NPCLoader.NPCCount &&
                !BossAlive && Intact(AltarCenter) && HasParticipant())
            {
                RitualTicks = 1;
                SyncWorld();
            }
        }
        else if (++RitualTicks == 90)
        {
            PlacedOrbMask = 0;
            SyncWorld();
        }
        else if (RitualTicks == 120)
            Summon();

        if (Main.netMode != NetmodeID.Server && RitualTicks > 0)
            RitualEffects();
    }

    private static bool HasParticipant()
    {
        foreach (Player p in Main.ActivePlayers)
            if (SkyAiEncounterSystem.Alive(p) && IsInArena(p.Center) &&
                (Main.netMode != NetmodeID.Server ||
                    !Netplay.Clients[p.whoAmI].PendingTermination && Netplay.Clients[p.whoAmI].IsConnected()))
                return true;
        return false;
    }

    private static void Summon()
    {
        Vector2 pos = SkyAiLayout.World(AltarCenter, 0, -12);
        int slot = Main.maxNPCs;
        if (bossType > 0 && bossType < NPCLoader.NPCCount && !BossAlive && Intact(AltarCenter) && HasParticipant())
            slot = NPC.NewNPC(new EntitySource_Misc("GlitchAltar"), (int)pos.X,
                (int)pos.Y + ContentSamples.NpcsByNetId[bossType].height / 2, bossType);
        RitualTicks = 0;
        if ((uint)slot >= Main.maxNPCs || !Main.npc[slot].active || Main.npc[slot].type != bossType)
        {
            PlacedOrbMask = Full;
            retryDelay = 120;
            SyncWorld();
            return;
        }
        NPC npc = Main.npc[slot];
        npc.Center = pos;
        npc.netUpdate = true;
        SyncWorld();
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, slot);
            SkyAiPackets.Reply(-1, AltarReply.Summoned, 0, slot);
        }
        OnBossSummoned(slot);
    }

    private static void OnBossSummoned(int slot)
    {
        if (Main.netMode != NetmodeID.Server)
        {
            Main.NewText(Text("Summoned", "The Glitch King has awoken!", "乱码王已苏醒！"), Color.HotPink);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.55f }, Focus);
            Burst(Focus, Color.Cyan, 52, 12f);
        }
        OnBossSpawned?.Invoke(slot, AltarCenter);
    }

    private static readonly Color[] Colors =
        [new(255, 95, 40), new(47, 180, 255), new(255, 235, 128), new(195, 86, 255)];
    private static Vector2 Focus => Origin - new Vector2(0, 133);
    private static Vector2 OrbPosition(int i)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 rest = Origin + new Vector2((i - 1.5f) * 39f, -61 + 4 * MathF.Sin(time * 2.7f + i * 1.4f));
        if (RitualTicks == 0)
            return rest;
        float t = Math.Min(1f, RitualTicks / 89f);
        float angle = i * MathHelper.PiOver2 + MathHelper.TwoPi * (t * 0.5f + 3.5f * t * t);
        Vector2 orbit = Focus + angle.ToRotationVector2() * new Vector2(111, 66) * (1 - t * t);
        return Vector2.SmoothStep(rest, orbit, Math.Min(1, t * 4));
    }

    private static void Burst(Vector2 at, Color color, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(speed, speed);
            Dust d = Dust.NewDustPerfect(at, DustID.TintableDustLighted, velocity, 0, color, Main.rand.NextFloat(0.9f, 1.8f));
            d.noGravity = true;
        }
    }

    private static void PlacementEffects(byte orb)
    {
        Vector2 at = OrbPosition(orb);
        SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -0.3f + orb * 0.2f, Volume = 0.7f }, at);
        Burst(at, Colors[orb], 20, 4);
    }

    private static void RitualEffects()
    {
        int tick = RitualTicks;
        if (tick < 90)
        {
            if (tick is 2 or 22 or 39 or 53 or 64 or 72 or 78 or 83 or 87)
                SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.65f + tick * 0.017f, Volume = 0.7f }, Focus);
            for (int i = 0; i < 4; i++)
            {
                Vector2 pos = OrbPosition(i);
                Lighting.AddLight(pos, Colors[i].ToVector3() * 0.7f);
                Burst(pos, Colors[i], tick < 60 ? 1 : 3, 2 + tick / 20f);
            }
        }
        else
        {
            if (tick == 90)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.7f }, Focus);
            Lighting.AddLight(Focus, new Vector3(0.9f, 0.55f, 1.1f));
            Burst(Focus, tick % 2 == 0 ? Color.Cyan : Color.HotPink, tick == 90 ? 64 : 5, 11);
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !Active)
            return;
        Vector2 center = Focus - Main.screenPosition;
        if (center.X < -300 || center.X > Main.screenWidth + 300 || center.Y < -300 ||
            center.Y > Main.screenHeight + 300 || !Intact(AltarCenter))
            return;
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        if (RitualTicks < 90)
            for (int i = 0; i < 4; i++)
                DrawOrb(batch, i);
        if (RitualTicks > 0)
            DrawRift(batch, center);
        else if (PlacedOrbMask != Full && !BossAlive && Main.LocalPlayer.DistanceSQ(Origin) <= 320 * 320)
        {
            int count = System.Numerics.BitOperations.PopCount((uint)PlacedOrbMask);
            string hint = Text("Progress", "Altar [{0}/4] · Right-click to insert an orb", "祭坛 [{0}/4] · 右键镶嵌宝珠");
            Utils.DrawBorderString(batch, string.Format(hint, count), center + new Vector2(0, 25),
                Color.LightCyan, 0.85f, 0.5f, 0.5f);
        }
        batch.End();
    }

    private static void DrawOrb(SpriteBatch batch, int i)
    {
        int type = OrbType(i);
        Main.instance.LoadItem(type);
        Texture2D texture = TextureAssets.Item[type].Value;
        Vector2 pivot = new(texture.Width / 2f, texture.Height / 2f);
        Vector2 pos = OrbPosition(i) - Main.screenPosition;
        float angle = Main.GlobalTimeWrappedHourly * 0.6f + i * 1.5f + RitualTicks * 0.13f;
        float scale = 30f / Math.Max(texture.Width, texture.Height);
        bool placed = (PlacedOrbMask & (1 << i)) != 0;
        Color tint = Colors[i];
        if (placed)
        {
            Color glow = new(tint.R, tint.G, tint.B, (byte)0);
            for (int j = 0; j < 6; j++)
            {
                Vector2 shift = (angle + j * MathHelper.TwoPi / 6).ToRotationVector2() * 3;
                batch.Draw(texture, pos + shift, null, glow * 0.23f, angle, pivot, scale, SpriteEffects.None, 0);
            }
            if (RitualTicks > 0)
                for (int j = 0; j < 5; j++)
                {
                    int seed = RitualTicks * 5 + j * 31 + i * 17;
                    Vector2 shard = pos + new Vector2(seed % 41 - 20, seed * 7 % 37 - 18);
                    Pixel(batch, shard, 3 + seed % 10, 3, j % 2 == 0 ? tint : Color.White);
                }
        }
        batch.Draw(texture, pos, null, placed ? Color.White : tint * 0.24f, angle, pivot, scale, SpriteEffects.None, 0);
    }

    private static void Pixel(SpriteBatch batch, Vector2 pos, int w, int h, Color tint) =>
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)pos.X - w / 2, (int)pos.Y - h / 2, w, h),
            new Rectangle(0, 0, 1, 1), tint);

    private static void DrawRift(SpriteBatch batch, Vector2 center)
    {
        int tick = RitualTicks;
        float opening = MathHelper.Clamp((tick - 56) / 34f, 0, 1);
        if (opening == 0)
            return;
        if (tick >= 90)
            for (int wave = 0; wave < 3; wave++)
            {
                float t = (tick - 90 - wave * 6) / 22f;
                if (t < 0 || t > 1)
                    continue;
                for (int i = 0; i < 112; i++)
                {
                    Vector2 dir = (i * MathHelper.TwoPi / 112).ToRotationVector2();
                    Pixel(batch, center + dir * (24 + 180 * t), 8, 5,
                        (wave == 1 ? Color.HotPink : Color.Cyan) * (1 - t));
                }
            }
        for (int row = -11; row <= 11; row++)
        {
            float width = MathF.Sqrt(121 - row * row) * 5 * opening;
            int tear = (tick * 17 + row * 31) % 13 - 6;
            Vector2 pos = center + new Vector2(tear, row * 5) * opening;
            int w = (int)width;
            Pixel(batch, pos + new Vector2(-4, 0), w + 5, 5, Color.Cyan);
            Pixel(batch, pos + new Vector2(4, 0), w + 5, 5, Color.HotPink);
            Pixel(batch, pos, w, 5, Color.Black);
        }
    }
}
