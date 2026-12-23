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

    internal static int Swamp(Player player) => player.GetModPlayer<HarborPlayer>() is
        { Region: Region, Room: -1, Sailing: false, InHarbor: true } ? Swamp(player.Center.ToTileCoordinates()) : 0;

    internal static int VillageEdge(int side) => (Center + side * Radius + (side > 0 ? 1 : 0)) * 16;
}

public sealed class GroveSpawn : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (!Grove.Active)
            return;
        if (Grove.Sanctuary(player.Center.ToTileCoordinates()))
            maxSpawns = 0;
        else if (Grove.Swamp(player) != 0)
        {
            spawnRate = Math.Min(spawnRate, 165);
            maxSpawns = Math.Min(maxSpawns, 5);
        }
    }

    public override void EditSpawnRange(Player player, ref int spawnRangeX, ref int spawnRangeY,
        ref int safeRangeX, ref int safeRangeY)
    {
        // Tighten the tile exclusion. Vanilla still checks the screen area of every player.
        if (Grove.Active && Grove.Swamp(player) != 0)
            safeRangeX = Math.Min(safeRangeX, 38);
    }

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
        if (side == 0 || side != hunter)
            return;
        pool[ModContent.NPCType<CursedZombieArm>()] = spawnInfo.Water ? .35f : 1.3f;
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
        float nearest = 1600 * 1600;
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
