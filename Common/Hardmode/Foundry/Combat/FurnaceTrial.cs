using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode.Engineer;
using FracturedRefrain.Common.Hardmode.ForgeArms;
using FracturedRefrain.Common.Hardmode.NightShift;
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
    internal const int Duration = 60 * 60, Integrity = 5;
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

    internal static int Weapon(int index) => index switch
    {
        0 => ModContent.ItemType<GreatFurnace>(),
        1 => ModContent.ItemType<HellBell>(),
        2 => ModContent.ItemType<FurnaceBellows>(),
        _ => ModContent.ItemType<ObsidianChandelier>()
    };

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
        p.active && !p.dead && !p.ghost && Main.player[p.whoAmI] == p && p.WithinRange(center, Radius) &&
        FoundryWorld.Bounds.Contains(p.Center.ToTileCoordinates());

    public static void Start(Player p)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ShatteredFirmamentSystem.InMainWorld ||
            !p.active || p.dead || p.ghost || p.noItems || p.CCed || !Main.hardMode) return;
        Point furnace = FoundryWorld.Node(StationKind.Furnace);
        Vector2 center = furnace.ToWorldCoordinates(8, -36);
        if (!FoundryWorld.Bounds.Contains(furnace) || !Expedition.InReach(p, furnace.X, furnace.Y) ||
            !Nearby(p, center)) return;
        if (Active || cooldown > 0 || Conflict())
        {
            Say(p, "Busy");
            return;
        }

        var patterns = new List<int>(4);
        for (int i = 0; i < 4; i++)
            if (FoundryAccess.Has(i)) patterns.Add(i);
        if (!NPC.downedMechBossAny || patterns.Count == 0)
        {
            Say(p, "Locked");
            return;
        }

        int slot = NPC.NewNPC(new EntitySource_WorldEvent(), (int)center.X, (int)center.Y,
            ModContent.NPCType<WeaponBlank>(), ai0: patterns[Main.rand.Next(patterns.Count)], ai1: Integrity);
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
        int tick = (int)++core.ai[2];
        if (tick >= Duration)
        {
            Finish(true);
            return;
        }
        if (tick % 120 == 0) core.netUpdate = true;
        if (tick % 150 == 60)
        {
            int wave = tick / 150;
            bool hammer = wave % 2 == 0;
            // Switch sides every pair so each player sees both warning patterns.
            Player target = crew[(crew.Count == 2 ? wave + wave / 2 : wave) % crew.Count];
            Vector2 origin = target.Center - Vector2.UnitY * 108;
            if (hammer)
                Hazard<TrialHammer>(origin, 21);
            else
                for (int i = -1; i <= 1; ++i)
                    Hazard<TrialPour>(origin + Vector2.UnitX * (i * 96), 16);
        }

        // Leave enough time for the last attackers to reach the weapon.
        if (tick % 180 == 90 && tick <= Duration - 180)
        {
            int side = tick / 180 % 2 == 0 ? -1 : 1;
            if (!SendScrap(side, tick) || (crew.Count >= 2 && !SendScrap(-side, tick)))
                Finish(false); // A full NPC table cannot yield a free clear.
        }
    }

    private static void Hazard<T>(Vector2 origin, int damage) where T : ModProjectile =>
        Projectile.NewProjectile(blank.NPC.GetSource_FromAI(), origin, Vector2.Zero,
            ModContent.ProjectileType<T>(), damage, 0, Main.myPlayer, -60);

    private static bool SendScrap(int side, int tick)
    {
        NPC core = blank.NPC;
        float distance = Math.Min(360, (FoundryWorld.Bounds.Width / 2 - 4) * 16);
        Vector2 at = core.Center + new Vector2(side * distance, tick / 180 % 3 * 24 - 24);
        int slot = NPC.NewNPC(core.GetSource_FromAI(), (int)at.X, (int)at.Y, ModContent.NPCType<StrayGear>(),
            ai0: core.whoAmI, ai1: tick < Duration * 2 / 3 ? 2.6f : 3.2f);
        if (slot >= Main.maxNPCs) return false;
        Main.npc[slot].netUpdate = true;
        return true;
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
            core.DropItemInstanced(core.position, core.Size, Weapon((int)core.ai[0]), 1, true);
        }
        foreach (Player p in crew) Say(p, success ? "Success" : "Failed");
        crew.Clear();
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is StrayGear || npc.ModNPC == finished)
                ChiefEngineer.Despawn(npc);
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (projectile.ModProjectile is TrialHazard)
                projectile.Kill();
    }
}
