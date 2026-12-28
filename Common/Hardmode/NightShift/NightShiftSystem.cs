using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Hardmode.Engineer;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Chat;
using Terraria.GameContent;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode.NightShift;

public sealed class ShiftBell : ModItem
{
    public override string LocalizationCategory => "NightShift.Items";

    public override void SetDefaults()
    {
        Item.width = Item.height = 24;
        Item.rare = ItemRarityID.Pink;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 30;
        Item.UseSound = SoundID.Item35;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && Main.myPlayer == player.whoAmI)
        {
            if (player.altFunctionUse == 2) NightShiftSystem.RequestDirect(player);
            else Expedition.Request(ExpeditionAction.Shift);
        }
        return true;
    }

    public override void AddRecipes() => CreateRecipe().AddRecipeGroup(RecipeGroupID.IronBar, 5)
        .AddIngredient(ItemID.Wire, 10).AddTile(TileID.Anvils).Register();
}

public sealed class NightShiftSystem : ModSystem
{
    private const string Prefix = "Mods.FracturedRefrain.NightShift.";
    private const string SaveKey = "NightShiftUsed";
    private const int Radius = 100 * 16, StationRadius = 52;
    private const string MetKey = "MetChiefEngineer";
    private static bool used, met;
    private static readonly ulong[] nextRequest = new ulong[Main.maxPlayers];
    private static bool Unlocked => ShiftRules.Unlocked(met, Expedition.Has(Record.Engineer));
    private static int crewId;
    private static int stage, tags, quota, pause;
    private static Vector2 bell, west, east;
    private static int away, spawnDelay, spawnIndex;
    private static ChiefEngineer engineer;
    public static bool Active => stage != 0;
    private static bool OnShift => stage is >= 1 and <= 3 && pause == 0;

    internal static Asset<Texture2D> Badge { get; private set; }

    public override void PostSetupContent()
    {
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            Badge = ModContent.Request<Texture2D>(ModContent.GetInstance<Foundry.EmployeeBadge>().Texture);
    }

    public override void Unload() => Badge = null;

    public override void ClearWorld()
    {
        used = met = false;
        Array.Clear(nextRequest);
        stage = tags = quota = pause = away = spawnDelay = spawnIndex = 0;
        bell = west = east = Vector2.Zero;
        engineer = null;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (used) tag[SaveKey] = true;
        if (Unlocked) tag[MetKey] = true;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        used = tag.GetBool(SaveKey);
        met = tag.GetBool(MetKey);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(used);
        writer.Write((byte)stage);
        writer.Write((byte)tags);
        writer.Write((byte)quota);
        writer.Write((ushort)pause);
        writer.WriteVector2(bell);
        writer.WriteVector2(west);
        writer.WriteVector2(east);
        writer.Write(Unlocked);
    }

    public override void NetReceive(BinaryReader reader)
    {
        used = reader.ReadBoolean();
        stage = reader.ReadByte();
        tags = reader.ReadByte();
        quota = reader.ReadByte();
        pause = reader.ReadUInt16();
        bell = reader.ReadVector2();
        west = reader.ReadVector2();
        east = reader.ReadVector2();
        met = reader.ReadBoolean();
    }

    private static void Sync()
    {
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }

    private static void Say(string key, Player only = null)
    {
        if (Main.netMode != NetmodeID.Server)
            Main.NewText(Language.GetTextValue(Prefix + key), Color.Gold);
        else if (only != null)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Prefix + key), Color.Gold, only.whoAmI);
        else
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(Prefix + key), Color.Gold);
    }

    internal static void AnnounceFence() => Say("Fence");

    private static bool Conflict()
    {
        if (Foundry.FurnaceTrial.Active || Outings.PierLights.Active || Main.invasionType != 0 || Main.pumpkinMoon || Main.snowMoon || DD2Event.Ongoing ||
            NPC.LunarApocalypseIsUp) return true;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]) return true;
        return false;
    }

    internal static bool Nearby(Player p) => p.active && !p.dead && !p.ghost && p.WithinRange(bell, Radius);
    internal static bool InBounds(NPC npc) => OnShift && npc.ai[3] == -stage &&
        npc.ModNPC is ShiftMachine machine && machine.CrewId == crewId && npc.WithinRange(bell, Radius + 400);

    // Keep the two stations around the original use position, including on uneven ground.
    private static bool Station(Vector2 center, int side, out Vector2 point)
    {
        for (int dx = 0; dx <= 8; dx++)
        for (int dy = 0; dy <= 32; dy++)
        {
            point = center + new Vector2(side * (24 - dx) * 16, (dy % 2 == 0 ? dy : -dy - 1) * 8);
            if (!Collision.SolidCollision(point - new Vector2(16, 21), 32, 42)) return true;
        }
        point = default;
        return false;
    }

    public override void Load()
    {
        PacketHandler.Register(PacketType.ShiftDirect, (_, sender, size) =>
        {
            if (size != 1 || Main.netMode != NetmodeID.Server || (uint)sender >= Main.maxPlayers) return;
            var client = Netplay.Clients[sender];
            if (!ShiftRules.Connected(client.State, client.PendingTermination) ||
                nextRequest[sender] > Main.GameUpdateCount) return;
            nextRequest[sender] = Main.GameUpdateCount + 30;
            Start(Main.player[sender], true);
        });
        PacketHandler.Register(PacketType.ShiftRestore, (_, _, size) =>
        {
            if (size == 1 && Main.netMode == NetmodeID.MultiplayerClient && ShatteredFirmamentSystem.InMainWorld)
                Restore(Main.LocalPlayer);
        });
    }

    internal static void RequestDirect(Player p)
    {
        if (Main.netMode == NetmodeID.SinglePlayer) Start(p, true);
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            ModPacket packet = ModContent.GetInstance<FracturedRefrain>().GetPacket();
            packet.Write((byte)PacketType.ShiftDirect);
            packet.Send();
        }
    }

    private static void Restore(Player player)
    {
        if (!player.active || player.dead || player.ghost) return;
        int gain = player.statLifeMax2 - player.statLife;
        ShiftRules.Refill(ref player.statLife, player.statLifeMax2, ref player.potionDelay,
            () => player.ClearBuff(BuffID.PotionSickness));
        if (Main.netMode == NetmodeID.Server)
            PacketHandler.Notify(PacketType.ShiftRestore, player.whoAmI);
        else
        {
            if (gain > 0) player.HealEffect(gain);
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                NetMessage.SendData(MessageID.PlayerLifeMana, number: player.whoAmI);
                NetMessage.SendData(MessageID.PlayerBuffs, number: player.whoAmI);
            }
        }
    }

    public static void Start(Player p, bool direct = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !p.active || p.dead || p.ghost || p.CCed || p.noItems || p.HeldItem.ModItem is not ShiftBell) return;
        if (!Main.hardMode || !NPC.downedMechBoss1 || !NPC.downedMechBoss2 || !NPC.downedMechBoss3 ||
            Main.dayTime || Main.time >= 16200 || !p.ZoneOverworldHeight)
        {
            Say("Closed", p);
            return;
        }
        if (direct && !Unlocked)
        {
            Say("Locked", p);
            return;
        }
        if (ShiftRules.NightLocked(direct, used))
        {
            Say("Used", p);
            return;
        }
        if (Active || Conflict())
        {
            Say("Busy", p);
            return;
        }
        Point tile = p.Center.ToTileCoordinates();
        if (!WorldGen.InWorld(tile.X, tile.Y, 52) || (!direct &&
            (!Station(p.Center, -1, out west) || !Station(p.Center, 1, out east))))
        {
            Say("Blocked", p);
            return;
        }
        bell = p.Center;
        if (direct)
        {
            if (!Summon(p, true)) Say("Busy", p);
            return;
        }
        used = true;
        quota = ShiftRules.SoloQuota;
        foreach (Player other in Main.ActivePlayers)
            if (other != p && Nearby(other)) quota = ShiftRules.GroupQuota;
        crewId = 1 + (int)(Main.GameUpdateCount & 0x7FFFFF);
        stage = 1;
        tags = pause = away = spawnDelay = spawnIndex = 0;
        Say("Start");
        Sync();
    }

    private static bool CrewPresent()
    {
        foreach (Player player in Main.ActivePlayers)
            if (Nearby(player)) return true;
        return false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (pause > 0) pause = ShiftRules.Countdown(pause, CrewPresent());
            return;
        }
        if (used && Main.dayTime)
        {
            used = false;
            Sync();
        }
        if (!Active) return;
        if (stage == 5)
        {
            if (!engineer.NPC.active || engineer.NPC.ModNPC != engineer) End(false);
            return;
        }
        if (Main.dayTime || Conflict())
        {
            End(false);
            return;
        }
        Player present = null;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Nearby(p)) continue;
            present ??= p;
            if (OnShift && tags == quota && (p.WithinRange(west, StationRadius) || p.WithinRange(east, StationRadius)))
            {
                CheckOut(p);
                return;
            }
        }
        bool counting = pause > 0;
        pause = ShiftRules.Countdown(pause, present != null);
        if (present == null)
        {
            if (++away >= 900) End(false);
            return;
        }
        if (away > 0 && pause > 0) Sync();
        away = 0;
        if (stage == 4)
        {
            if (pause == 0) Summon(present, false);
            return;
        }
        if (counting)
        {
            if (pause == 0)
            {
                Say(stage == 2 ? "Counter" : "Survey");
                Sync();
            }
            return;
        }
        if (tags < quota && --spawnDelay <= 0)
        {
            spawnDelay = Spawn() ? ShiftRules.Interval(quota) : 10;
        }
    }

    private static bool Spawn()
    {
        int count = 0, marked = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not ShiftMachine machine || machine.CrewId != crewId) continue;
            ++count;
            if (npc.ai[3] < 0) ++marked;
        }
        // Reserve the last existing order for one foreman. A despawn never consumes the order.
        bool finale = ShiftRules.FinalOrder(quota, tags, marked);
        if (!finale && (tags + marked >= quota - 1 || count >= ShiftRules.CrewLimit(quota))) return false;
        int type = finale ? ModContent.NPCType<YellowForeman>() : (stage, spawnIndex % 4) switch
        {
            (3, 0 or 2) => ModContent.NPCType<ChalkSurveyor>(),
            (2, 0) or (3, 1) => ModContent.NPCType<LadderCart>(),
            (2, 1) or (3, 3) => ModContent.NPCType<WelderDrone>(),
            (_, 1 or 3) => ModContent.NPCType<RivetGunner>(),
            _ => ModContent.NPCType<LineRoller>()
        };
        int side = spawnIndex % 2 == 0 ? -1 : 1;
        if (type == ModContent.NPCType<WelderDrone>()) side = stage == 2 ? -1 : 1;
        Vector2 spawn = bell + new Vector2(side * 35 * 16, -160);
        if (type == ModContent.NPCType<LineRoller>() || type == ModContent.NPCType<LadderCart>())
        {
            if (Station(bell + new Vector2(side * 11 * 16, 0), side, out Vector2 ground))
                spawn = ground + new Vector2(0, 20);
            else
                type = ModContent.NPCType<RivetGunner>();
        }
        int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(),
            (int)spawn.X, (int)spawn.Y, type, ai3: -stage);
        if ((uint)index >= Main.maxNPCs) return false;
        ((ShiftMachine)Main.npc[index].ModNPC).CrewId = crewId;
        Main.npc[index].netUpdate = true;
        ++spawnIndex;
        if (finale) Say("Foreman");
        return true;
    }

    internal static void Credit(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !InBounds(npc) || tags >= quota || Main.dayTime) return;
        foreach (Player player in Main.ActivePlayers)
        {
            if (!Nearby(player)) continue;
            npc.ai[3] = 0;
            ++tags;
            if (ShiftRules.DropsPart(tags))
                Item.NewItem(npc.GetSource_Loot(), npc.Hitbox, ModContent.ItemType<ServicePart>());
            if (tags == quota) Say("Ready");
            Sync();
            return;
        }
    }

    private static void CheckOut(Player p)
    {
        ClearCrew();
        Item.NewItem(new Terraria.DataStructures.EntitySource_WorldEvent(), p.Hitbox,
            ModContent.ItemType<ServicePart>(), ShiftRules.CheckoutParts);
        ++stage;
        tags = spawnIndex = spawnDelay = away = 0;
        pause = stage == 4 ? ShiftRules.Arrival : ShiftRules.Break;
        Say(stage == 4 ? "Incoming" : "Break");
        Sync();
    }

    private static bool Summon(Player target, bool direct)
    {
        int slot = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(),
            (int)bell.X, (int)bell.Y - 220, ModContent.NPCType<ChiefEngineer>(), Target: target.whoAmI);
        if ((uint)slot >= Main.maxNPCs) return false;
        engineer = (ChiefEngineer)Main.npc[slot].ModNPC;
        engineer.NPC.netUpdate = true;
        stage = 5;
        met = true;
        foreach (Player player in Main.ActivePlayers)
            if (ShiftRules.Restore(direct, player.WithinRange(bell, Radius), !player.dead && !player.ghost))
                Restore(player);
        Say("Chief");
        Sync();
        return true;
    }

    private static void ClearCrew()
    {
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is ShiftMachine machine && machine.CrewId == crewId) ChiefEngineer.Despawn(npc);
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is ShiftHazard) shot.Kill();
    }

    public static void Win()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || stage != 5) return;
        End(true);
        Expedition.Mark(Record.Engineer);
    }

    private static void End(bool victory)
    {
        ClearCrew();
        engineer = null;
        stage = pause = quota = tags = 0;
        Say(victory ? "Win" : "End");
        Sync();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || stage is < 1 or > 4) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Midnight Shift", Draw, InterfaceScaleType.UI));
    }

    private static bool Draw()
    {
        if (Main.gameMenu || Main.mapFullscreen || Main.hideUI || !Nearby(Main.LocalPlayer)) return true;
        string text = stage == 4 ? Language.GetTextValue(Prefix + "Countdown", (pause + 59) / 60) :
            pause > 0 ? Language.GetTextValue(Prefix + "Rest", (pause + 59) / 60) :
            Language.GetTextValue(Prefix + "Count", stage, tags, quota);
        Vector2 viewport = Main.ScreenSize.ToVector2();
        float scale = Math.Min(.95f, (viewport.X - 40) / Math.Max(1, FontAssets.MouseText.Value.MeasureString(text).X));
        Utils.DrawBorderString(Main.spriteBatch, text, new Vector2(viewport.X / 2, viewport.Y - 72),
            Color.Gold, scale, .5f);
        if (stage == 4)
        {
            Vector2 center = Vector2.Transform(bell - Vector2.UnitY * 220 - Main.screenPosition,
                Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
            float zoom = Main.GameViewMatrix.Zoom.X / Main.UIScale;
            float progress = 1 - pause / (float)ShiftRules.Arrival;
            EngineerDraw.Rim(center, (60 + progress * 108) * zoom, .56f, progress * 4, Color.Gold, 64);
            EngineerDraw.Rim(center, (228 - progress * 80) * zoom, .48f, -progress * 4, Color.Orange, 64);
        }
        else if (tags == quota)
        {
            DrawStation(west);
            DrawStation(east);
        }
        return true;
    }

    private static void DrawStation(Vector2 point)
    {
        Vector2 center = Vector2.Transform(point - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
        Vector2 edge = Vector2.Clamp(center, new Vector2(80, 100), Main.ScreenSize.ToVector2() - new Vector2(80, 80));
        float radius = StationRadius * Main.GameViewMatrix.Zoom.X / Main.UIScale;
        if (edge == center)
            ShiftSigns.Ring(center, radius, Color.Gold);
        else
            ShiftSigns.Dots(edge, edge + (center - edge).SafeNormalize(Vector2.Zero) * 42, Color.Gold);
        Utils.DrawBorderString(Main.spriteBatch, Language.GetTextValue(Prefix + "CheckOut"),
            edge - Vector2.UnitY * Math.Min(radius + 20, 80), Color.Gold, .9f, .5f);
    }
}
