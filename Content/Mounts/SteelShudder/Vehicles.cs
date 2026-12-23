using FracturedRefrain.Content.Buffs.SteelShudder;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Mounts.SteelShudder;

internal sealed class SmartMechanicalArmMount() : CityMount<SmartMechanicalArmBuff>(8, .42f, 24, 10)
{
    public override void UpdateEffects(Player player)
    {
        player.blockRange += 5;
        player.tileSpeed += .5f;
        player.wallSpeed += .5f;
        player.autoJump = true;
        player.stepSpeed = 3;
    }
}
internal sealed class SharedBikeMount() : CityMount<SharedBikeBuff>(11, .72f, 14, 4);
internal sealed class FoldingScooterMount() : CityMount<FoldingScooterBuff>(15, .28f, 6, 6);
