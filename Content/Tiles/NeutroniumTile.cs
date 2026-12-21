using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles;

public sealed class NeutroniumTile : ModTile
{
    public override void Load() => On_Wiring.DeActive += PreventDeactivation;

    public override void Unload() => On_Wiring.DeActive -= PreventDeactivation;

    private void PreventDeactivation(On_Wiring.orig_DeActive orig, int i, int j)
    {
        // Wiring skips CanKillTile when the space above the block is empty.
        Tile tile = Main.tile[i, j];
        if (!tile.HasTile || tile.TileType != Type)
            orig(i, j);
    }

    public override void SetStaticDefaults()
    {
        Main.tileSolid[Type] = true;
        Main.tileBlockLight[Type] = true;
        Main.tileNoSunLight[Type] = true;
        TileID.Sets.CanBeClearedDuringGeneration[Type] = false;
        TileID.Sets.CanBeClearedDuringOreRunner[Type] = false;
        TileID.Sets.AvoidedByMeteorLanding[Type] = true;
        MinPick = int.MaxValue;
        HitSound = SoundID.Tink;
        DustType = DustID.Obsidian;
        AddMapEntry(new Color(39, 36, 51), CreateMapEntryName());
    }

    public override bool CanKillTile(int i, int j, ref bool blockDamaged)
    {
        blockDamaged = false;
        return false;
    }

    public override bool CanExplode(int i, int j) => false;

    public override bool CanReplace(int i, int j, int tileTypeBeingPlaced) => false;

    public override bool Slope(int i, int j) => false;
}
