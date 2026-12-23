using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Content.NPCs.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.ShamanGrove;

internal static partial class Grove
{
    // Zero is not huntable. The two swamps never share a target.
    internal static int Swamp(Point tile) => tile.Y is < HarborMap.Ceiling or >= HarborMap.Floor ||
        !Forest(tile.X) || Village(tile.X) ? 0 : Math.Sign(tile.X - Center);

    internal static int Swamp(Player player) => player.active && !player.dead && !player.ghost &&
        player.GetModPlayer<HarborPlayer>() is
        { Region: Region, Room: -1, Sailing: false, InHarbor: true, InAnyArcade: false } ? Swamp(player.Center.ToTileCoordinates()) : 0;

    internal static int VillageEdge(int side) => (Center + side * Radius + (side > 0 ? 1 : 0)) * 16;
}

public sealed class GroveSpawn : GlobalNPC
{
    private const int Range = 96, Safe = 54, Limit = 7, Interval = 82;
    private const int ReliefDistance = 40;
    private static readonly ulong[] NextSpawn = new ulong[2];
    internal static void Reset() => Array.Clear(NextSpawn);

    private static bool Repellent(Player player) => player.calmed || player.sunflower || player.invis ||
        player.anglerSetSpawnReduction || player.ZonePeaceCandle || player.HeldItem.type == ItemID.PeaceCandle ||
        player.isNearFairy();

    private static int Population(int side)
    {
        int count = 0;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is SwampEnemy && Math.Sign(npc.ai[3]) == side)
                count++;
        return count;
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (!Grove.Active)
            return;
        int side = Grove.Swamp(player);
        if (Grove.Sanctuary(player.Center.ToTileCoordinates()) || side != 0 && Population(side) >= Limit)
            maxSpawns = 0;
        else if (side != 0 && maxSpawns > 0 && !Repellent(player))
        {
            spawnRate = Math.Min(spawnRate, Interval);
            maxSpawns = Math.Clamp(maxSpawns, 6, Limit);
        }
    }

    public override void EditSpawnRange(Player player, ref int spawnRangeX, ref int spawnRangeY,
        ref int safeRangeX, ref int safeRangeY)
    {
        if (!Grove.Active || Grove.Swamp(player) == 0)
            return;
        spawnRangeX = Range;
        safeRangeX = Safe;
        // This hook only runs after vanilla passes its cap and interval roll.
        TryRelief(player, safeRangeY);
    }

    // The second NPC.SpawnNPC exclusion expands the screen by safeRange
    // pixels, not tiles, for every active player.
    internal static bool ScreenClear(Point ground, int safeY)
    {
        Rectangle tile = new(ground.X * 16, ground.Y * 16, 16, 16);
        foreach (Player p in Main.ActivePlayers)
        {
            Rectangle screen = new((int)p.Center.X - NPC.sWidth / 2 - Safe,
                (int)p.Center.Y - NPC.sHeight / 2 - safeY, NPC.sWidth + 2 * Safe, NPC.sHeight + 2 * safeY);
            if (screen.Intersects(tile))
                return false;
        }
        return true;
    }

    private static bool Landing(Point ground)
    {
        int x = ground.X, y = ground.Y;
        if (!WorldGen.SolidTile(x, y))
            return false;
        for (int i = x - 1; i <= x + 1; i++)
        for (int j = y - 3; j < y; j++)
        {
            Tile tile = Main.tile[i, j];
            if (tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] ||
                tile.LiquidAmount > 0 && tile.LiquidType != LiquidID.Water)
                return false;
        }
        return !Main.wallHouse[Main.tile[x, y - 1].WallType];
    }

    internal static bool TryRelief(Player player, int safeY)
    {
        int side = Grove.Swamp(player);
        if (side == 0 || !Grove.Active || Main.netMode == NetmodeID.MultiplayerClient)
            return false;
        ref ulong next = ref NextSpawn[side < 0 ? 0 : 1];
        if (Main.GameUpdateCount < next || Population(side) >= Limit ||
            Math.Abs(player.Center.Y / 16 - HarborMap.Ground) > 24)
            return false;
        int players = 0;
        foreach (Player p in Main.ActivePlayers)
            if (Grove.Swamp(p) == side)
            {
                if (Repellent(p))
                    return false;
                players++;
            }
        if (players < 2)
            return false;

        int origin = (int)(player.position.X / 16);
        Point choice = default;
        int choices = 0;
        for (int x = origin - Range; x < origin + Range; x++)
        {
            Point ground = new(x, Grove.Surface(x));
            if (Grove.Swamp(ground) != side)
                continue;
            // Be conservative. Any uncovered column could support a natural
            // spawn (including platforms above the water or player builds).
            if (ScreenClear(ground, safeY))
                return false;
            if (Math.Abs(x * 16 + 8 - Grove.VillageEdge(side)) < 13 * 16 || !Landing(ground))
                continue;
            bool clear = true;
            foreach (Player p in Main.ActivePlayers)
                if (Math.Abs(p.Center.X - (x * 16 + 8)) < ReliefDistance * 16)
                    clear = false;
            if (clear && Main.rand.Next(++choices) == 0)
                choice = ground;
        }
        if (choices == 0)
            return false;
        bool water = Grove.IsCursedWater(choice - new Point(0, 2));
        float weight = ArmWeight(water);
        int type = Main.rand.NextFloat(1 + weight) < weight
            ? ModContent.NPCType<CursedZombieArm>() : ModContent.NPCType<CursedWraith>();
        int slot = NPC.NewNPC(Entity.GetSource_NaturalSpawn(), choice.X * 16 + 8, choice.Y * 16, type);
        if (slot >= Main.maxNPCs)
            return false;
        Main.npc[slot].netUpdate = true;
        next = Main.GameUpdateCount + 180;
        return true;
    }

    private static float ArmWeight(bool water) => water ? .55f : 1.3f;

    public override void EditSpawnPool(IDictionary<int, float> pool, NPCSpawnInfo spawnInfo)
    {
        if (!Grove.Active)
            return;
        Point tile = new(spawnInfo.SpawnTileX, spawnInfo.SpawnTileY);
        int side = Grove.Swamp(tile);
        int hunter = Grove.Swamp(spawnInfo.Player);
        if (side == 0 && hunter == 0 && !Grove.Sanctuary(tile))
            return;
        pool.Clear();
        if (side == 0 || side != hunter || Population(side) >= Limit)
            return;
        pool[ModContent.NPCType<CursedZombieArm>()] = ArmWeight(spawnInfo.Water);
        pool[ModContent.NPCType<CursedWraith>()] = 1;
    }
}

internal abstract class SwampEnemy : ModNPC
{
    public override string LocalizationCategory => "ShamanGrove";
    protected int Side => Math.Sign(NPC.ai[3]);

    public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC.ai[3] = NPC.Center.X < Grove.Center * 16 ? -1 : 1;
        Repelled();
        NPC.netUpdate = true;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        Grove.Active && Side != 0 && Grove.Swamp(target) == Side;

    public sealed override void AI()
    {
        if (!Grove.Active)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                HarborResidentSystem.Remove(NPC);
            return;
        }
        if (Side == 0)
            return;
        Player target = null;
        float nearest = 2000 * 2000;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.ghost || Grove.Swamp(player) != Side)
                continue;
            float distance = NPC.DistanceSQ(player.Center);
            if (distance < nearest)
            {
                nearest = distance;
                target = player;
            }
        }
        if (target != null && NPC.target != target.whoAmI)
        {
            NPC.target = target.whoAmI;
            Sync();
        }
        if (!Repelled() && target != null)
            Hunt(target);
        else
        {
            if (NPC.ai[1] != 0)
            {
                NPC.ai[1] = 0;
                Sync();
            }
            NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, Side * (NPC.noGravity ? 4 : 1.7f), .16f);
            if (NPC.noGravity)
                NPC.velocity.Y *= .92f;
            else if (NPC.collideX && NPC.collideY)
                NPC.velocity.Y = -5;
            if (target == null)
                NPC.EncourageDespawn(150);
        }
        NPC.spriteDirection = NPC.velocity.X >= 0 ? 1 : -1;
        if (Main.netMode != NetmodeID.Server)
            Visuals();
    }

    // ai[3] preserves the home shore even after knockback. Brake within six tiles,
    // and don't re-engage until safely outside the ward.
    internal bool Repelled()
    {
        int edge = Grove.VillageEdge(Side);
        float gap = (NPC.Center.X - edge) * Side - NPC.width / 2f;
        if (gap < 0)
        {
            NPC.position.X -= gap * Side;
            gap = 0;
            Sync();
        }
        if (NPC.velocity.X * Side < -gap)
            NPC.velocity.X = -gap * Side;
        bool retreat = Math.Abs(NPC.ai[3]) == 2;
        if (retreat ? gap > 13 * 16 : gap < 6 * 16)
        {
            retreat = !retreat;
            NPC.ai[3] = (retreat ? 2 : 1) * Side;
            Sync();
        }
        return retreat;
    }

    protected void Sync()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            NPC.netUpdate = true;
    }

    protected abstract void Hunt(Player target);
    protected abstract void Visuals();
}
