using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Hardmode.Foundry;
using FracturedRefrain.Common.Hardmode.NightShift;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class MirrorHandle : ModItem
{
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Outings/Pier/{Name}";
    public override string LocalizationCategory => "Pier.Items";

    public override void SetDefaults()
    {
        Item.value = Item.buyPrice(silver: 25);
        Item.width = Item.height = 24;
        Item.rare = ItemRarityID.LightRed;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = Item.useAnimation = 14;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (Main.netMode != NetmodeID.Server && Main.myPlayer == player.whoAmI)
            PierLights.Use(player);
        return true;
    }

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Glass, 6)
        .AddRecipeGroup(RecipeGroupID.IronBar, 2).AddTile(TileID.WorkBenches)
        .AddCondition(Condition.Hardmode).Register();
}

public sealed class PierLights : ModSystem
{
    internal const string Prefix = "Mods.FracturedRefrain.Pier.";
    private static byte selected;
    private static int sequence;
    internal static bool Active => NPC.AnyNPCs(ModContent.NPCType<PierLantern>());

    public override void ClearWorld() => selected = 0;

    internal static void Say(Player p, string key)
    {
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Prefix + key), Color.Gold, p.whoAmI);
        else
            Main.NewText(Language.GetTextValue(Prefix + key), Color.Gold);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || Main.mapFullscreen || Main.playerInventory ||
            Main.LocalPlayer.HeldItem.ModItem is not MirrorHandle) return;
        int i = layers.FindIndex(l => l.Name == "Vanilla: Mouse Text");
        if (i >= 0) layers.Insert(i, new LegacyGameInterfaceLayer("FracturedRefrain: Lighthouse", () =>
        {
            int tier = Current()?.Tier ?? selected;
            string mode = Language.GetTextValue(Prefix + "Mode" + tier);
            Utils.DrawBorderString(Main.spriteBatch, $"{tier + 1}/3   {mode}",
                new Vector2(Main.screenWidth / 2f, Main.screenHeight - 40), Color.Wheat, .9f, .5f, .5f);
            return true;
        }, InterfaceScaleType.UI));
    }

    internal static PierLantern Current()
    {
        int slot = NPC.FindFirstNPC(ModContent.NPCType<PierLantern>());
        return slot < 0 ? null : Main.npc[slot].ModNPC as PierLantern;
    }

    internal static void Use(Player p)
    {
        PierLantern lantern = Current();
        if (p.altFunctionUse == 2 && lantern == null)
        {
            selected = (byte)((selected + 1) % 3);
            Say(p, "Mode" + selected);
            return;
        }
        if (lantern == null)
            Expedition.Request(ExpeditionAction.Pier, selected);
        else if (!lantern.Near(p))
            Say(p, "Busy");
        else
            lantern.RequestTurn(p.altFunctionUse == 2);
    }

    internal static void Handle(Player p, byte data, int x, int y)
    {
        // Expedition has already checked player state, world and request rate.
        if (Main.netMode == NetmodeID.MultiplayerClient || p.HeldItem.ModItem is not MirrorHandle ||
            !Main.hardMode || data > 14) return;
        if (data >= 3)
        {
            Current()?.Turn(p, (data - 3) % 6, x, y, data >= 9);
            return;
        }
        if (x != 0 || y != 0) return;
        Point at = p.Center.ToTileCoordinates();
        if (!WorldGen.InWorld(at.X, at.Y, 12) || !WorldGen.oceanDepths(at.X, at.Y))
            Say(p, "Beach");
        else if (data == 1 && !(NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3))
            Say(p, "Mechs");
        else if (data == 2 && !NPC.downedPlantBoss)
            Say(p, "Plant");
        else if (Active || NightShiftSystem.Active || FurnaceTrial.Active || NPC.AnyNPCs(ModContent.NPCType<Puff.PuffCaptain>()))
            Say(p, "Busy");
        else
        {
            sequence = sequence % short.MaxValue + 1;
            // Keep the outer mirrors inside the visible world at either map edge.
            int centerX = Math.Clamp((int)p.Center.X, 55 * 16, (Main.maxTilesX - 55) * 16);
            int id = NPC.NewNPC(p.GetSource_ItemUse(p.HeldItem), centerX, (int)p.Center.Y,
                ModContent.NPCType<PierLantern>(), ai0: data, ai1: sequence);
            if ((uint)id >= Main.maxNPCs)
            {
                Say(p, "Busy");
                return;
            }
            Main.npc[id].netUpdate = true;
            Say(p, "Start");
        }
    }
}

public sealed partial class PierLantern : ModNPC
{
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Outings/Pier/{Name}";
    public override string LocalizationCategory => "Pier.NPCs";
    private const int Duration = 90 * 60;
    private readonly MirrorCircuit circuit = new();
    private readonly int[] reservedUntil = new int[6], operatorId = new int[6];
    internal int Tier => (int)NPC.ai[0];
    private int Session => (int)NPC.ai[1];
    private int Age => (int)NPC.ai[2];
    private int Mirrors => Tier == 2 ? 6 : 3;
    private int absent;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 16;
        NPC.lifeMax = 10;
        NPC.aiStyle = -1;
        NPC.hide = true;
        NPC.friendly = NPC.dontTakeDamage = NPC.dontCountMe = true;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.knockBackResist = NPC.value = NPC.npcSlots = 0;
    }

    public override bool CheckActive() => false;
    public override bool CanBeHitByNPC(NPC attacker) => false;
    public override bool PreKill() => false;
    public override void SendExtraAI(BinaryWriter writer) => circuit.Send(writer);
    public override void ReceiveExtraAI(BinaryReader reader) => circuit.Receive(reader);

    public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        for (int i = 0; i < Mirrors; i++)
            circuit.Direction[i] = (byte)Main.rand.Next(4);
        // Always start with at least one turn to make.
        circuit.Direction[0] = 2;
    }

    internal bool Near(Player p) => p.active && !p.dead && !p.ghost && p.WithinRange(NPC.Center, 32 * 16);

    internal void Turn(Player p, int mirror, int session, int revision, bool reverse)
    {
        if (mirror >= Mirrors || session != Session || revision != circuit.Revision[mirror] ||
            !Near(p) || !p.WithinRange(Position(mirror), 24 * 16)) return;
        if (Age < reservedUntil[mirror] && operatorId[mirror] != p.whoAmI)
        {
            PierLights.Say(p, "Reserved");
            return;
        }
        circuit.Click(mirror, reverse);
        operatorId[mirror] = p.whoAmI;
        reservedUntil[mirror] = Age + 36;
        NPC.netUpdate = true;
    }

    public override void AI()
    {
        NPC.velocity = Vector2.Zero;
        NPC.timeLeft = 750;
        NPC.ai[2] = Math.Min(Age + 1, Duration);
        if (Main.netMode == NetmodeID.MultiplayerClient) return;

        absent++;
        foreach (Player p in Main.ActivePlayers)
            if (Near(p)) { absent = 0; break; }
        if (absent == 0 && (circuit.Expose(Tier) || Age % 30 == 0))
            NPC.netUpdate = true;
        if (absent < 300 && Age < Duration && !circuit.Finished) return;

        NPC.active = false;
        NPC.netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
        if (circuit.Finished) OutingLog.AwardTier(Tier);
        foreach (Player p in Main.ActivePlayers)
            if (Near(p)) PierLights.Say(p, circuit.Finished ? "Success" : "Time");
    }
}

public sealed class QuietPier : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (PierLights.Current()?.Near(player) != true) return;
        spawnRate *= 8;
        maxSpawns = Math.Max(1, maxSpawns / 4);
    }
}
