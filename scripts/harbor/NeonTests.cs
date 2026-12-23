using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Arcade;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using FracturedRefrain.Common.Systems.SkyAi.Neon;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.Neon;
using Microsoft.Xna.Framework;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.Core;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

internal static class NeonTests
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
    private const SkyAiKind Neon = SkyAiKind.Neon;
    private static void Check(bool ok, string message)
    {
        if (!ok)
            throw new InvalidOperationException(message);
    }

    // Substitute SDK tile IDs with the same collision properties for tML's registry.
    internal static void RegisterTiles()
    {
        var types = (ushort[,])typeof(SkyAiStructureTile).GetField("Types", Hidden).GetValue(null);
        foreach (Part part in Enum.GetValues<Part>())
            types[(int)Neon, (int)part] = part switch
            {
                Part.Platform => TileID.Platforms,
                Part.Core => TileID.Statues,
                Part.Button => TileID.Sunflower,
                Part.Lamp => TileID.Torches,
                _ => TileID.Stone
            };
    }

    internal static void VerifyMap()
    {
        Check(SkyAiWorldSystem.TryGetCenter(Neon, out Point c) && c == new Point(6400, 220) &&
            SkyAiWorldSystem.IntactCore(Neon, c) && SkyAiWorldSystem.IsSiteOpen(Neon), "Missing Neon cabinet");
        Check(Protection(c) == new Rectangle(6296, 148, 209, 145) &&
            new Rectangle(6200, 0, 400, 500).Contains(Protection(c)), "Neon reservation");
        Check(HarborArcade.Center == new Point(6000, 220) && HarborSystem.HasArcade &&
            Protection(HarborArcade.Center) == new Rectangle(5896, 148, 209, 145) &&
            !Protection(c).Intersects(Protection(HarborArcade.Center)) &&
            SkyAiWorldSystem.IntactCore(SkyAiKind.Claude, HarborArcade.Center) &&
            HiddenArcadeView.Hidden(6000, 220) && !HiddenArcadeView.Hidden(6200, 220), "Separate Claude cabinet");
        for (int i = 0; i < HarborRooms.Count; i++)
            Check(!Protection(c).Intersects(HarborRooms.Interior(i)), $"Neon overlaps room {i}");
        Check(!GlitchAltarSystem.AltarBuilt && Kinds.Skip(1).All(k =>
            !SkyAiWorldSystem.TryGetCenter(k, out _) && !SkyAiWorldSystem.IsSiteOpen(k)), "Other sites in Star Sea");
        var plan = Plan(Neon);
        for (int x = 6200; x < 6600; x++)
        for (int y = 0; y < 500; y++)
        {
            Tile tile = Main.tile[x, y];
            Point offset = new Point(x, y) - c;
            bool placed = plan.TryGetValue(offset, out var cell);
            int wall = Screen(offset) ? ArcadeWall.ScreenType : placed ? ArcadeWall.CasingType : WallID.None;
            Check(tile.HasTile == placed && tile.WallType == wall && tile.IsWallFullbright == (wall != WallID.None) &&
                (!placed || tile.TileType == SkyAiStructureTile.TypeFor(Neon, cell.Part) && tile.IsTileFullbright &&
                tile.TileFrameY == cell.Y && (cell.Part == Part.Platform || tile.TileFrameX == cell.X)), $"Neon tile {x},{y}");
        }
        Check(HiddenArcadeView.Hidden(c.X, c.Y) && !HiddenArcadeView.Hidden(c.X, 600), "Arcade map mask");
    }

    internal static void Run(HarborPlayer a, HarborPlayer b, StarSeaSubworld sea)
    {
        Main.myPlayer = 254;
        var system = new HarborSystem();
        var sites = new SkyAiWorldSystem();
        var encounters = new SkyAiEncounterSystem();
        static void Act(HarborPlayer visitor, HarborAction action)
        {
            visitor.Delay = 0;
            HarborSystem.Handle(visitor.Player, action, 0);
        }
        static void Approach(HarborPlayer visitor)
        {
            visitor.Shore(Grove.Region);
            visitor.Player.Bottom = Grove.Door(Grove.Secret).ToWorldCoordinates(8, 0);
            visitor.Enter(Grove.Secret);
            Check(visitor.Room == Grove.Secret, "Secret chamber");
        }
        // Lose the registry and one core cell. A partial site must not be overwritten.
        sites.ClearWorld();
        Point core = Grove.NeonCenter + new Point(0, 38);
        Tile center = Main.tile[core.X, core.Y];
        center.HasTile = false;
        sea.PostReadFile();
        Check(!SkyAiWorldSystem.IsSiteOpen(Neon) && !center.HasTile, "Do not rebuild a partial site");
        center.HasTile = true;
        sea.PostReadFile();
        Check(SkyAiWorldSystem.IsSiteOpen(Neon), "Recover an intact site without a record");
        Approach(a);
        Approach(b);
        a.Player.inventory[0] = new Item { type = ItemID.Emerald, stack = 1 };
        Act(a, HarborAction.LeafAltar);
        Check(!HarborSystem.LeafPlaced && a.Room == Grove.Secret, "Distant altar");
        a.Player.Bottom = b.Player.Bottom = Grove.Altar.ToWorldCoordinates(8, 0);
        Act(b, HarborAction.LeafAltar);
        Check(!HarborSystem.LeafPlaced && !b.InNeonArcade && b.Room == Grove.Secret, "Missing leaf");
        Act(a, HarborAction.LeafAltar);
        Check(a.InNeonArcade && a.Room == -1 && a.Player.HasItem(ItemID.Emerald) && HarborSystem.LeafPlaced &&
            HarborSystem.Near(a.Player, Grove.NeonEntry, 0) && HarborPlayer.Safe(a.Player.position, a.Player) &&
            !b.CanBeTeleportedTo(a.Player.position, "test"), "First entry");

        b.Shore(0);
        b.Player.Bottom = HarborArcade.Door.ToWorldCoordinates(8, 0);
        b.Player.inventory[0] = new Item(HarborArcade.FlameType);
        Act(b, HarborAction.Socket);
        Act(b, HarborAction.EnterArcade);
        b.Player.wingTimeMax = 300;
        b.PostUpdateEquips();
        b.PreUpdateMovement();
        b.Constrain();
        Act(b, HarborAction.LeaveNeon);
        Act(a, HarborAction.LeaveArcade);
        Check(b.InArcade && !b.InNeonArcade && a.InNeonArcade && !a.InArcade &&
            b.Player.wingTimeMax == 300 && !b.FlightRestricted && !SkyAiWorldSystem.Admitted(b.Player, Neon) &&
            !SkyAiArcadeSceneEffect.InRange(b.Player) && SkyAiWorldSystem.Admitted(a.Player, Neon) &&
            !a.CanBeTeleportedTo(b.Player.position, "test") && !b.CanBeTeleportedTo(a.Player.position, "test"),
            "Independent Claude and Neon visits");
        Act(b, HarborAction.LeaveArcade);
        Check(!b.InAnyArcade && HarborSystem.Near(b.Player, HarborArcade.Door) && a.InNeonArcade, "Independent exit");
        Approach(b);
        var harbor = new TagCompound();
        var cabinet = new TagCompound();
        system.SaveWorldData(harbor);
        sites.SaveWorldData(cabinet);
        Check(harbor.GetBool("ShamanGroveLeafPlaced") && cabinet.GetByte("SkyAiBuiltMask") == 1 &&
            !cabinet.ContainsKey("SkyAiClaudeX") && !cabinet.GetBool("DownedSkyAiNeon"), "World keys");
        sites.ClearWorld();
        system.ClearWorld();
        sites.LoadWorldData(cabinet);
        system.LoadWorldData(harbor);
        sea.PostReadFile();
        VerifyMap();
        Check(HarborSystem.LeafPlaced && !b.Player.HasItem(ItemID.Emerald), "Shared leaf");
        Check(!SkyAiArcadeSceneEffect.InRange(b.Player), "No arcade sky in the chamber");
        a.Player.Center = World(Grove.NeonCenter, 30, -30);
        a.Player.wingTimeMax = 300;
        a.PostUpdateEquips();
        a.Constrain();
        Check(a.InNeonArcade && a.Player.wingTimeMax == 300 && a.Player.Center == World(Grove.NeonCenter, 30, -30) &&
            SkyAiArcadeSceneEffect.InRange(a.Player) && !StarTide.Submerged(a.Player.Bottom), "Free flight");
        a.Player.Bottom = Grove.NeonEntry.ToWorldCoordinates(8, 0);
        VerifyCollisionHooks();
        RegisterBoss();
        Main.netMode = NetmodeID.Server;
        Main.GameMode = GameModeID.Master;
        for (int i = 0; i < NetMessage.buffer.Length; i++)
            NetMessage.buffer[i] = new MessageBuffer { broadcast = i < 2 };
        var inbox = new GroveTests.Inbox();
        Array.Fill(Netplay.Clients, new RemoteClient(), 2, Netplay.Clients.Length - 2);
        Netplay.Clients[0] = new RemoteClient { State = 10, Socket = new GroveTests.Inbox() };
        Netplay.Clients[1] = new RemoteClient { State = 10, Socket = inbox };
        static void Send(int from, params byte[] data)
        {
            using var frame = new MemoryStream([(byte)(4 + data.Length), 0, 250, 0, .. data]);
            frame.Position = 4;
            PacketHandler.Handle(new BinaryReader(frame), from);
        }
        sites.PostUpdateEverything();
        Check(Main.npc.Any(n => n.active && n.ModNPC is NeonBoss guard && guard.CanChat() &&
            n.lifeMax == 16200), "Master guard");
        b.Player.Bottom = a.Player.Bottom;
        Send(1, 13, 0, 0, 0, 0, 0, 0);
        Send(0, 13, 1, 0, 0, 0, 0, 0);
        Send(0, 13, 0, 1, 0, 0, 0);
        Check(SkyAiEncounterSystem.Get(Neon) == null, "Unauthorized, other kind or truncated challenge");
        b.Player.Bottom = Grove.Altar.ToWorldCoordinates(8, 0);
        SkyAiWorldSystem.SkyAiGoodWorld = true;
        Send(0, 13, 0, 1, 0, 0, 0, 0);
        var s = SkyAiEncounterSystem.Get(Neon);
        Check(s is { RecruitTicks: 120, Count: 1 } && s.Boss.NPC.lifeMax == 21600, "Legendary challenge");
        for (int tick = 0; tick < 20; tick++)
            encounters.PostUpdateEverything();
        b.Delay = 0;
        Send(1, 28, 17, 0);
        Check(b.InNeonArcade && b.Player.Bottom == a.Player.Bottom && inbox.Frames.Any(frame =>
            frame.SequenceEqual(new byte[] { 9, 0, 250, 0, 29, 1, 0, 3, 34 })), "Late arrival by shared leaf");
        byte[] id = BitConverter.GetBytes(s.Id);
        Send(1, [13, 0, 0, .. id]);
        Check(s.RecruitTicks == 100 && s.Count == 2 && inbox.Frames.Any(frame =>
            frame.Length == 23 && frame[4] == 14 && frame[14] == 0 && BitConverter.ToInt32(frame, 19) == 100), "Join by dialogue");
        foreach (int i in new[] { 0, 1 })
            Send(i, [15, 0, .. id, 1, 0, 0, 0, 0]);
        for (int tick = 0; tick < 100; tick++)
            encounters.PostUpdateEverything();
        Check(s.Count == 2 && s.WaitingForAck && !s.Fighting, "Await both confirmations");
        foreach (int i in new[] { 0, 1 })
            Send(i, [15, 0, .. id, 2, 0, 0, 0, 0]);
        encounters.PostUpdateEverything();
        Check(s.Fighting && s.Boss.Allows(0) && s.Boss.Allows(1), "Both players fighting");
        using (var snapshot = new MemoryStream())
        {
            s.Boss.SendExtraAI(new BinaryWriter(snapshot));
            Check(System.Numerics.BitOperations.PopCount(BitConverter.ToUInt32(snapshot.ToArray(), (int)snapshot.Length - 4)) == 17,
                "Neon dodge deck");
        }
        a.Player.Bottom = Grove.NeonExit.ToWorldCoordinates(8, 0);
        a.Delay = 0;
        Send(0, 28, 18, 0);
        Check(a.Room == Grove.Secret && !a.InNeonArcade && !s.Contains(0) && s.Count == 1 &&
            HarborSystem.Near(a.Player, Grove.Entry(Grove.Secret)), "Exit removes one member");
        b.Player.dead = true;
        b.Constrain();
        Check(!b.InNeonArcade && !s.Valid && !SkyAiWorldSystem.IsDowned(Neon), "Death aborts encounter");
        Main.netMode = NetmodeID.SinglePlayer;
        b.Player.dead = false;
        b.OnRespawn();
        b.Constrain();
        Check(b.Player.Center.Y >= 500 * 16, "No respawn in Neon");
        a.Player.Bottom = Grove.Altar.ToWorldCoordinates(8, 0);
        Act(a, HarborAction.LeafAltar);
        Check(a.InNeonArcade, "Replay");
        sites.PostUpdateEverything();
        Check(SkyAiEncounterSystem.TryChallenge(a.Player, Neon, 0, 0), "Rematch via guard");
        s = SkyAiEncounterSystem.Get(Neon);
        SkyAiEncounterSystem.Acknowledge(0, Neon, s.Id, 1, 0);
        for (int tick = 0; tick < 120; tick++)
            encounters.PostUpdateEverything();
        SkyAiEncounterSystem.Acknowledge(0, Neon, s.Id, 2, 0);
        encounters.PostUpdateEverything();
        var orb = new DarkOrb();
        typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(orb, new Item { type = ItemID.Amethyst });
        ContentInstance.Register(orb);
        s.Boss.NPC.life = 0;
        Check(s.Boss.CheckDead() && !s.Boss.PreKill() && SkyAiWorldSystem.IsDowned(Neon) &&
            Main.item.Count(it => it is { active: true, type: ItemID.Amethyst }) == 1, "Victory and one shared orb");
        sites.SaveWorldData(cabinet);
        Check(cabinet.GetBool("DownedSkyAiNeon"), "Persistent victory");
        sites.ClearWorld();
        sites.LoadWorldData(cabinet);
        sea.PostReadFile();
        Check(SkyAiWorldSystem.IsDowned(Neon) && SkyAiWorldSystem.IsSiteOpen(Neon), "Victory on reload");

        using var bytes = new MemoryStream();
        var writer = new BinaryWriter(bytes);
        sites.NetSend(writer);
        Check(bytes.Length == 18 && bytes.ToArray()[0] == 1 && bytes.ToArray()[1] == 1 &&
            bytes.ToArray().Skip(6).All(x => x == 0), "Only Neon in WorldData");
        system.NetSend(writer);
        sites.ClearWorld();
        system.ClearWorld();
        Main.netMode = NetmodeID.MultiplayerClient;
        bytes.Position = 0;
        var reader = new BinaryReader(bytes);
        sites.NetReceive(reader);
        system.NetReceive(reader);
        Check(bytes.Position == bytes.Length && SkyAiWorldSystem.IsDowned(Neon) &&
            SkyAiWorldSystem.IsSiteOpen(Neon) && HarborSystem.LeafPlaced && HarborSystem.HasArcade &&
            bytes.ToArray()[^2] == 0xc6 && bytes.ToArray()[^1] == 1, "Client WorldData");
        Send(256, 29, 1, 20, 3, 34);
        Send(256, 29, 1, 0, 0, 34);
        foreach (byte flags in new byte[] { 10, 14, 18, 35, 38, 42, 50 })
            Send(256, 29, 1, 0, 3, flags);
        Check(!b.InNeonArcade && !b.InArcade && !b.Lit && b.Room == -1 && b.Region == 0, "Reject malformed visit");
        Send(256, 29, 1, 0, 3, 34);
        Check(b.InNeonArcade && !b.InArcade && b.Room == -1, "Client admission");
        Send(256, 29, 1, 20, 3, 2);
        Check(!b.InNeonArcade && b.Room == Grove.Secret, "Client return");
        Main.netMode = NetmodeID.SinglePlayer;
        a.Player.Bottom = HarborMap.Arrival.ToWorldCoordinates(8, 0);
        a.Constrain();
        Check(!a.InNeonArcade && a.Region == 0 && a.Player.Center.Y >= 500 * 16, "Mirror clears visit");
        Approach(a);
        a.Player.Bottom = Grove.Altar.ToWorldCoordinates(8, 0);
        // Flood the primary Neon floor search window and verify fallback landing onto the inner platform.
        for (int dx = -8; dx <= 8; dx++)
        for (int dy = 1; dy <= 9; dy++)
        {
            Tile wet = Main.tile[Grove.NeonEntry.X + dx, Grove.NeonEntry.Y - dy];
            wet.LiquidType = LiquidID.Water;
            wet.LiquidAmount = 255;
        }
        Act(a, HarborAction.LeafAltar);
        Check(a.InNeonArcade && Grove.NeonRoom.Contains(a.Player.Center.ToTileCoordinates()) &&
            HarborPlayer.Safe(a.Player.position, a.Player), "Fallback Neon platform landing when floor is flooded");
        for (int dx = -8; dx <= 8; dx++)
        for (int dy = 1; dy <= 9; dy++)
            Main.tile[Grove.NeonEntry.X + dx, Grove.NeonEntry.Y - dy].LiquidAmount = 0;
        a.PlayerDisconnect();
        Check(!a.InNeonArcade, "Disconnect");
        a.OnEnterWorld();
        a.Arrive();
        Check(HarborSystem.Near(a.Player, HarborMap.Arrival), "Reconnect");
        Approach(a);
        a.Player.Bottom = Grove.Altar.ToWorldCoordinates(8, 0);
        Act(a, HarborAction.LeafAltar);
        Check(a.InNeonArcade, "Visit before world return");
        HarborSystem.ReturnToMain(a.Player);
        Check(!a.InNeonArcade && !HarborMap.Active, "World exit revokes admission");
        bytes.SetLength(0);
        sites.NetSend(writer);
        Check(bytes.Length == 18 && bytes.ToArray().All(x => x == 0), "Main world sends zeros");
        CheckFirmament(sites);
        Console.WriteLine("PASS  Star Sea Neon layout, leaf, visits, free flight, packets 13–15 and 28–29, Master/Legendary, victory, return, death, disconnect and Firmament isolation");
    }

    private sealed class Firmament : IFirmamentTravel
    {
        public bool InMainWorld => false;
        public bool InFirmament => true;
        public void Exit() => throw new InvalidOperationException();
    }

    private static void CheckFirmament(SkyAiWorldSystem sites)
    {
        sites.ClearWorld();
        ShatteredFirmamentSystem.Travel = new Firmament();
        Main.maxTilesX = 3200;
        Main.maxTilesY = 1400;
        var saved = new TagCompound { ["SkyAiBuiltMask"] = (byte)15, ["SkyAiLayoutVersion"] = (byte)3 };
        foreach (SkyAiKind k in Kinds)
        {
            saved[$"SkyAi{k}X"] = new[] { 520, 1080, 2120, 2680 }[(int)k];
            saved[$"SkyAi{k}Y"] = 870;
            saved[$"DownedSkyAi{k}"] = true;
        }
        sites.LoadWorldData(saved);
        SkyAiWorldSystem.EnsureSites();
        foreach (SkyAiKind k in Kinds)
            Check(SkyAiWorldSystem.TryGetCenter(k, out _) && !SkyAiWorldSystem.IsSiteOpen(k) &&
                SkyAiWorldSystem.IsDowned(k), $"Closed but preserved Firmament site {k}");
    }

    private static void VerifyCollisionHooks()
    {
        // Run both manipulators on a private in-memory copy of this SDK's IL.
        // A pattern miss would prevent the real local player from joining.
        using var sdk = Mono.Cecil.ModuleDefinition.ReadModule(typeof(Main).Assembly.Location);
        void Apply(Type owner, string method, string hook)
        {
            var body = sdk.GetType(owner.FullName).Methods.Single(m => m.Name == method);
            using var context = new ILContext(body);
            context.Invoke(typeof(NeonHitDetection).GetMethod(hook, Hidden).CreateDelegate<ILContext.Manipulator>());
        }
        Apply(typeof(Projectile), "Damage", "HookProjectile");
        Apply(typeof(Player), "ProcessHitAgainstNPC", "HookSwing");
    }

    private static void RegisterBoss()
    {
        var template = new NeonBoss();
        int type = (int)typeof(NPCLoader).GetMethod("Register", Hidden).Invoke(null, [template]);
        SetFactory.ResizeArrays(false);
        LoaderUtils.ResetStaticMembers(typeof(NPCID));
        Array.Resize(ref Main.npcCatchable, NPCLoader.NPCCount);
        NPCID.Sets.NeedsExpertScaling[type] = true;
        NPCID.Sets.DontDoHardmodeScaling[type] = true;
        ContentSamples.NpcsByNetId[type] = new NPC { type = type, height = 44 };
        SkyAiWorldSystem.Register(Neon, type);
    }
}
