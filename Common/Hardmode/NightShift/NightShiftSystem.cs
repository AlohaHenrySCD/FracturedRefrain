using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Hardmode.Engineer;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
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

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && Main.myPlayer == player.whoAmI)
            Expedition.Request(ExpeditionAction.Shift);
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
    private static bool used;
    private static int stage, tags, quota, pause;
    private static Vector2 bell, west, east;
    private static int away, spawnDelay, spawnIndex;
    private static ChiefEngineer engineer;
    public static bool Active => stage != 0;
    private static bool OnShift => stage is >= 1 and <= 3 && pause == 0;

    public override void ClearWorld()
    {
        used = false;
        stage = tags = quota = pause = away = spawnDelay = spawnIndex = 0;
        bell = west = east = Vector2.Zero;
        engineer = null;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (used) tag[SaveKey] = true;
    }

    public override void LoadWorldData(TagCompound tag) => used = tag.GetBool(SaveKey);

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

    private static bool Conflict()
    {
        if (Foundry.FurnaceTrial.Active || Outings.PierLights.Active || Main.invasionType != 0 || Main.pumpkinMoon || Main.snowMoon || DD2Event.Ongoing ||
            NPC.LunarApocalypseIsUp) return true;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]) return true;
        return false;
    }

    internal static bool Nearby(Player p) => p.active && !p.dead && !p.ghost && p.WithinRange(bell, Radius);
    internal static bool InBounds(NPC npc) => OnShift && npc.WithinRange(bell, Radius + 400);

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

    public static void Start(Player p)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !p.active || p.dead || p.ghost || p.CCed || p.noItems || p.HeldItem.ModItem is not ShiftBell) return;
        if (!Main.hardMode || !NPC.downedMechBoss1 || !NPC.downedMechBoss2 || !NPC.downedMechBoss3 ||
            Main.dayTime || Main.time >= 16200 || !p.ZoneOverworldHeight)
        {
            Say("Closed", p);
            return;
        }
        if (used || Active || Conflict())
        {
            Say("Busy", p);
            return;
        }
        Point tile = p.Center.ToTileCoordinates();
        if (!WorldGen.InWorld(tile.X, tile.Y, 52) || !Station(p.Center, -1, out west) ||
            !Station(p.Center, 1, out east))
        {
            Say("Blocked", p);
            return;
        }
        used = true;
        bell = p.Center;
        quota = 6;
        foreach (Player other in Main.ActivePlayers)
            if (other != p && Nearby(other)) quota = 8;
        stage = 1;
        tags = pause = away = spawnDelay = spawnIndex = 0;
        Say("Start");
        Sync();
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (pause > 0) --pause;
            return;
        }
        if (used && Main.dayTime)
        {
            used = false;
            Sync();
        }
        if (!Active) return;
        if (stage == 4)
        {
            if (!engineer.NPC.active || engineer.NPC.ModNPC != engineer) End(false);
            return;
        }
        if (Main.dayTime || Conflict())
        {
            End(false);
            return;
        }
        bool present = false;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!Nearby(p)) continue;
            present = true;
            if (OnShift && tags == quota && (p.WithinRange(west, StationRadius) || p.WithinRange(east, StationRadius)))
            {
                CheckOut(p);
                return;
            }
        }
        if (!present)
        {
            if (++away >= 900) End(false);
            return;
        }
        away = 0;
        if (pause > 0)
        {
            if (--pause == 0) Sync();
            return;
        }
        if (tags < quota && --spawnDelay <= 0)
        {
            Spawn();
            spawnDelay = 75;
        }
    }

    private static void Spawn()
    {
        int count = 0, marked = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not ShiftMachine || npc.ai[3] > 0) continue;
            ++count;
            if (npc.ai[3] < 0) ++marked;
        }
        if (count >= (quota == 6 ? 4 : 5)) return;
        int type = (stage, spawnIndex % 4) switch
        {
            (3, 0 or 2) => ModContent.NPCType<ChalkSurveyor>(),
            (2, 0) or (3, 1) => ModContent.NPCType<LadderCart>(),
            (2, 1) or (3, 3) => ModContent.NPCType<WelderDrone>(),
            (_, 1 or 3) => ModContent.NPCType<RivetGunner>(),
            _ => ModContent.NPCType<LineRoller>()
        };
        int side = spawnIndex % 2 == 0 ? -1 : 1;
        Vector2 spawn = bell + new Vector2(side * 35 * 16, -160);
        if (type == ModContent.NPCType<LineRoller>() || type == ModContent.NPCType<LadderCart>())
        {
            if (Station(bell + new Vector2(side * 11 * 16, 0), side, out Vector2 ground))
                spawn = ground + new Vector2(0, 20);
            else
                type = ModContent.NPCType<RivetGunner>();
        }
        int index = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(),
            (int)spawn.X, (int)spawn.Y, type, ai3: tags + marked < quota ? -stage : 0);
        if (index >= Main.maxNPCs) return;
        Main.npc[index].netUpdate = true;
        ++spawnIndex;
    }

    internal static void Credit(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !OnShift || npc.ai[3] != -stage ||
            tags >= quota || Main.dayTime || !npc.WithinRange(bell, Radius + 400)) return;
        foreach (Player player in Main.ActivePlayers)
        {
            if (!Nearby(player)) continue;
            npc.ai[3] = 0;
            Item.NewItem(npc.GetSource_Loot(), npc.Hitbox, ModContent.ItemType<ServicePart>());
            if (++tags == quota) Say("Ready");
            Sync();
            return;
        }
    }

    private static void CheckOut(Player p)
    {
        ClearCrew();
        if (stage == 3)
        {
            int slot = NPC.NewNPC(new Terraria.DataStructures.EntitySource_WorldEvent(),
                (int)bell.X, (int)bell.Y - 220, ModContent.NPCType<ChiefEngineer>(), Target: p.whoAmI);
            if (slot >= Main.maxNPCs) return; // Retry while inside, before paying the bonus.
            engineer = (ChiefEngineer)Main.npc[slot].ModNPC;
            engineer.NPC.netUpdate = true;
        }
        Item.NewItem(new Terraria.DataStructures.EntitySource_WorldEvent(), p.Hitbox, ModContent.ItemType<ServicePart>(), 2);
        ++stage;
        tags = spawnIndex = spawnDelay = away = 0;
        pause = stage == 4 ? 0 : 600;
        Say(stage == 4 ? "Chief" : "Break");
        Sync();
    }

    private static void ClearCrew()
    {
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is ShiftMachine && npc.ai[3] <= 0) ChiefEngineer.Despawn(npc);
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is ShiftHazard) shot.Kill();
    }

    public static void Win()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || stage != 4) return;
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
        if (Main.netMode == NetmodeID.Server || stage is < 1 or > 3) return;
        int index = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Midnight Shift", Draw, InterfaceScaleType.None));
    }

    private static bool Draw()
    {
        if (Main.gameMenu || Main.mapFullscreen || Main.hideUI || !Nearby(Main.LocalPlayer)) return true;
        string text = pause > 0 ? Language.GetTextValue(Prefix + "Rest", (pause + 59) / 60) :
            Language.GetTextValue(Prefix + "Count", stage, tags, quota);
        Utils.DrawBorderString(Main.spriteBatch, text, new Vector2(Main.screenWidth / 2f, Main.screenHeight - 72),
            Color.Gold, .95f, .5f);
        if (tags == quota)
        {
            DrawStation(west);
            DrawStation(east);
        }
        return true;
    }

    private static void DrawStation(Vector2 point)
    {
        Vector2 center = Vector2.Transform(point - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        Vector2 edge = Vector2.Clamp(center, new Vector2(80, 100), Main.ScreenSize.ToVector2() - new Vector2(80, 80));
        float radius = StationRadius * Main.GameViewMatrix.Zoom.X;
        if (edge == center)
            ShiftSigns.Ring(center, radius, Color.Gold);
        else
            ShiftSigns.Dots(edge, edge + (center - edge).SafeNormalize(Vector2.Zero) * 42, Color.Gold);
        Utils.DrawBorderString(Main.spriteBatch, Language.GetTextValue(Prefix + "CheckOut"),
            edge - Vector2.UnitY * Math.Min(radius + 20, 80), Color.Gold, .9f, .5f);
    }
}
