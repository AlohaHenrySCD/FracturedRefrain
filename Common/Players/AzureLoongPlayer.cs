using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class AzureLoongPlayer : ModPlayer
{
    internal bool thunderInfused; // Reserved for future thunder interactions.
    internal bool windstride;

    public override void ResetEffects() => thunderInfused = windstride = false;

    public override void PostUpdateEquips()
    {
        if (thunderInfused)
            Player.GetDamage(DamageClass.Generic) += 0.05f;
        if (windstride)
        {
            Player.buffImmune[BuffID.WindPushed] = true;
            Player.windPushed = false;
            Player.moveSpeed += 0.05f;
        }
    }
}
