using FracturedRefrain.Content.Projectiles;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.DrawLayers;

public sealed class FrostForkOrbitBackLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => PlayerDrawLayers.BeforeFirstVanillaLayer;

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) =>
        Main.netMode != NetmodeID.Server && !drawInfo.headOnlyRender && drawInfo.shadow == 0f;

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        // DrawBehind has already queued the orbit controllers for the foreground pass.
        foreach (int index in Main.instance.DrawCacheProjsOverPlayers)
        {
            Projectile projectile = Main.projectile[index];
            if (projectile.active && projectile.ModProjectile is FrostForkProj ring
                && Main.player[projectile.owner] == drawInfo.drawPlayer)
                ring.DrawOrbit(drawInfo.DrawDataCache);
        }
    }
}
