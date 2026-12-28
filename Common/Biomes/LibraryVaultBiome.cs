using FracturedRefrain.Common.Systems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Biomes;

public sealed class LibraryVaultBiome : ModBiome
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;
    public override int Music => MusicID.UndergroundHallow;

    public override bool IsBiomeActive(Player player) =>
        GrandLibraryWorldSystem.InVault(player.Center.ToTileCoordinates());
}
