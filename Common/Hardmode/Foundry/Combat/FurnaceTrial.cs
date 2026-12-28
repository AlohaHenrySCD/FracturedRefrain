using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode.Engineer;
using FracturedRefrain.Common.Hardmode.ForgeArms;
using FracturedRefrain.Common.Hardmode.NightShift;
using FracturedRefrain.Common.Hardmode.Wardrobe;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed class FurnaceTrial : ModSystem
{
    internal const string Prefix = "Mods.FracturedRefrain.FoundryCombat.";
    internal const int Duration = FoundryCombatRules.Duration, Integrity = FoundryCombatRules.Integrity;
    private const int Radius = 27 * 16;

    // This roster is server-only. A new connection never inherits a previous occupant's place.
    private static readonly List<Player> crew = new();
    private static WeaponBlank blank;
    private static int cooldown;
    public static bool Active => Main.netMode == NetmodeID.MultiplayerClient
        ? NPC.AnyNPCs(ModContent.NPCType<WeaponBlank>()) : blank != null;

    public override void Load() => On_Item.CanShimmer += CanShimmer;
    public override void Unload() => On_Item.CanShimmer -= CanShimmer;
    private static bool CanShimmer(On_Item.orig_CanShimmer orig, Item item) =>
        !TrialStamp.IsStamped(item) && orig(item);

    public override void ClearWorld()
    {
        crew.Clear();
        blank = null;
        cooldown = 0;
    }

    internal static bool Conflict()
    {
        if (NightShiftSystem.Active || Outings.PierLights.Active) return true;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]) return true;
        return false;
    }

    private static void Say(Player p, string key)
    {
        if (Main.netMode == NetmodeID.Server)
            Terraria.Chat.ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Prefix + key), Color.Gold, p.whoAmI);
        else
            Main.NewText(Language.GetTextValue(Prefix + key), Color.Gold);
    }

    private static bool Nearby(Player p, Vector2 center) =>
        p.active && (Main.netMode != NetmodeID.Server ||
            ShiftRules.Connected(Netplay.Clients[p.whoAmI].State, Netplay.Clients[p.whoAmI].PendingTermination)) &&
        !p.dead && !p.ghost && Main.player[p.whoAmI] == p && p.WithinRange(center, Radius) &&
        FoundryWorld.Bounds.Contains(p.Center.ToTileCoordinates());

    internal static void Start(Player p, int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !p.active || p.dead || p.ghost || p.noItems || p.CCed || !Main.hardMode) return;
        Point furnace = FoundryWorld.Node(StationKind.Furnace);
        Vector2 center = furnace.ToWorldCoordinates(8, -36);
        if (!FoundryWorld.Bounds.Contains(furnace) || !WorkshopRules.InStation(x - furnace.X, y - furnace.Y) ||
            !Expedition.InReach(p, x, y) || !Nearby(p, center)) return;
        if (Active || cooldown > 0 || Conflict())
        {
            Say(p, "Busy");
            return;
        }

        if (!NPC.downedMechBossAny)
        {
            Say(p, "Locked");
            return;
        }

        int slot = NPC.NewNPC(new EntitySource_WorldEvent(), (int)center.X, (int)center.Y,
            ModContent.NPCType<WeaponBlank>(), ai1: Integrity);
        if (slot >= Main.maxNPCs)
        {
            Say(p, "Busy");
            return;
        }
        blank = (WeaponBlank)Main.npc[slot].ModNPC;
        blank.NPC.Center = center;
        blank.NPC.netUpdate = true;
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is FoundryDebris) shot.Kill();
        foreach (Player other in Main.ActivePlayers)
            if (Nearby(other, center))
            {
                crew.Add(other);
                Say(other, "Start");
            }
    }

    internal static void Remove(Player player)
    {
        if (Main.netMode == NetmodeID.Server) crew.Remove(player);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        if (cooldown > 0) --cooldown;
        if (!Active) return;
        NPC core = blank.NPC;
        if (!core.active || Main.npc[core.whoAmI] != core || core.ModNPC != blank ||
            !ShatteredFirmamentSystem.InMainWorld || Conflict())
        {
            Finish(false);
            return;
        }

        for (int i = crew.Count - 1; i >= 0; i--)
        {
            Player p = crew[i];
            if (Nearby(p, core.Center)) continue;
            crew.RemoveAt(i);
            if (p.active && Main.player[p.whoAmI] == p) Say(p, "Out");
        }
        if (crew.Count == 0 || core.ai[1] <= 0)
        {
            Finish(false);
            return;
        }
        int tick = (int)++core.ai[3];
        if (++core.ai[2] >= Duration)
        {
            Finish(true);
            return;
        }
        if (tick % 60 == 0) core.netUpdate = true;
        if (FoundryCombatRules.ValveDue(tick))
        {
            int side = tick / 480 % 2 == 0 ? -1 : 1;
            Vector2 at = core.Center + new Vector2(side * 112, -56);
            int slot = NPC.NewNPC(core.GetSource_FromAI(), (int)at.X, (int)at.Y,
                ModContent.NPCType<QuenchValve>(), ai0: core.whoAmI);
            if (slot < Main.maxNPCs)
            {
                Main.npc[slot].Center = at;
                Main.npc[slot].netUpdate = true;
            }
        }

        if (tick % 120 == 60 && core.ai[2] < Duration - 72)
        {
            int wave = tick / 120;
            Player target = crew[(crew.Count == 2 ? wave + wave / 2 : wave) % crew.Count];
            Vector2 origin = target.Center - Vector2.UnitY * 108;
            if (wave % 2 == 0)
                Hazard<TrialHammer>(origin, FoundryCombatRules.Hammer);
            else
                for (int i = -2; i <= 2; ++i)
                    Hazard<TrialPour>(origin + Vector2.UnitX * (i * 104), FoundryCombatRules.Rain);
        }

        if (tick % 120 == 30 && core.ai[2] < Duration - FoundryCombatRules.GearImpact(2))
        {
            int wave = tick / 120;
            int side = wave % 2 == 0 ? -1 : 1;
            if (!SendScrap(side, wave % 3) || (crew.Count >= 2 && !SendScrap(-side, (wave + 1) % 3)))
                Finish(false);
        }
    }

    private static void Hazard<T>(Vector2 origin, int damage) where T : ModProjectile =>
        Projectile.NewProjectile(blank.NPC.GetSource_FromAI(), origin, Vector2.Zero,
            ModContent.ProjectileType<T>(), damage, 0, Main.myPlayer, -54);

    private static bool SendScrap(int side, int kind)
    {
        NPC core = blank.NPC;
        float distance = Math.Min(360, (FoundryWorld.Bounds.Width / 2 - 4) * 16);
        Vector2 at = core.Center + Vector2.UnitX * side * distance;
        int slot = NPC.NewNPC(core.GetSource_FromAI(), (int)at.X, (int)at.Y, ModContent.NPCType<StrayGear>(),
            ai0: core.whoAmI, ai1: kind, ai2: side * distance);
        if (slot >= Main.maxNPCs) return false;
        Main.npc[slot].Center = at;
        Main.npc[slot].netUpdate = true;
        return true;
    }

    internal static void Quench(QuenchValve valve)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || blank == null) return;
        NPC core = blank.NPC;
        if (!core.active || core.ModNPC != blank ||
            !FoundryCombatRules.Quench(ref valve.NPC.ai[0], core.whoAmI, ref core.ai[2], ref core.ai[1])) return;
        core.netUpdate = true;
        ClearThreats();
        Projectile.NewProjectile(core.GetSource_FromAI(), core.Center, Vector2.Zero,
            ModContent.ProjectileType<QuenchWave>(), 0, 0, Main.myPlayer);
    }

    private static void ClearThreats()
    {
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is StrayGear) ChiefEngineer.Despawn(npc);
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.ModProjectile is TrialHazard) projectile.Kill();
    }

    private static void Finish(bool success)
    {
        WeaponBlank finished = blank;
        blank = null; // Consume this attempt before invoking any loot hooks.
        cooldown = success ? 1800 : 300;
        NPC core = finished.NPC;
        if (success)
        {
            Array.Clear(core.playerInteraction);
            foreach (Player p in crew) core.playerInteraction[p.whoAmI] = true;
            void Give(int type, int count) => core.DropItemInstanced(core.position, core.Size, type, count, true);
            Give(ModContent.ItemType<OverclockCore>(), 1);
            Give(ModContent.ItemType<FurnaceQuenchCrest>(), 1);
            Give(ModContent.ItemType<InfernalSteel>(), 24);
            Give(ModContent.ItemType<LivingMagma>(), 16);
            Give(ModContent.ItemType<DemonIchor>(), 4);
            Give(ModContent.ItemType<KilnGlass>(), 12);
            Give(ItemID.GoldCoin, 12);
            Give(ItemID.GreaterHealingPotion, 8);
            Give(ItemID.EndurancePotion, 3);
            Give(ItemID.LifeforcePotion, 3);
        }
        foreach (Player p in crew) Say(p, success ? "Success" : "Failed");
        crew.Clear();
        ClearThreats();
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is QuenchValve || npc.ModNPC == finished)
                ChiefEngineer.Despawn(npc);
    }
}
