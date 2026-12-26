using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// Only the set has to stay intact. The cuttable roots are independent axe targets.
public sealed class ForestTileGuard : GlobalTile
{
    internal static bool Protected => !WorldGen.gen && ForestWorld.Active;
    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) => !Protected;
    public override bool CanPlace(int i, int j, int type) => !Protected;
    public override bool CanExplode(int i, int j, int type) => !Protected;
    public override bool CanReplace(int i, int j, int type, int tileTypeBeingPlaced) => !Protected;
    public override bool Slope(int i, int j, int type) => !Protected;
}

public sealed class ForestWallGuard : GlobalWall
{
    public override bool CanPlace(int i, int j, int type) => !ForestTileGuard.Protected;
    public override bool CanExplode(int i, int j, int type) => !ForestTileGuard.Protected;

    public override void KillWall(int i, int j, int type, ref bool fail)
    {
        if (ForestTileGuard.Protected)
            fail = true;
    }
}

public sealed class ForestTools : GlobalItem
{
    public override bool CanUseItem(Item item, Player player)
    {
        if (!ForestWorld.Active)
            return true;
        if (item.type is ItemID.RodofDiscord or ItemID.RodOfHarmony)
            return ForestWorld.Resolved || ForestWorld.Fighting && (player.whoAmI != Main.myPlayer ||
                ForestMap.InArena(new Vector2(Player.tileTargetX, Player.tileTargetY) * 16));
        return item.createTile < TileID.Dirt && item.createWall <= 0 && item.type is not (
            ItemID.EmptyBucket or ItemID.WaterBucket or ItemID.LavaBucket or ItemID.HoneyBucket or
            ItemID.BottomlessBucket or ItemID.BottomlessLavaBucket or ItemID.BottomlessHoneyBucket or
            ItemID.BottomlessShimmerBucket or ItemID.SuperAbsorbantSponge or ItemID.HoneyAbsorbantSponge or
            ItemID.LavaAbsorbantSponge or ItemID.UltraAbsorbantSponge or ItemID.Actuator or ItemID.ActuationRod or
            ItemID.WetBomb or ItemID.LavaBomb or ItemID.HoneyBomb or ItemID.DryBomb or ItemID.DirtBomb or
            ItemID.DirtStickyBomb or ItemID.TeleportationPotion);
    }
}

public sealed class ForestSpawns : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (ForestWorld.Active)
            maxSpawns = 0;
    }
}
