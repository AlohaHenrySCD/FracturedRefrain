using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class RainSpine : ModProjectile
{
    internal const int Speed = 14, Lifetime = 46;
    public override string Texture => ForestFoe.Art + Name;
    public override string LocalizationCategory => "ForestFoes.Projectiles";

    public override void SetDefaults()
    {
        Projectile.aiStyle = -1;
        Projectile.width = Projectile.height = 14;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.timeLeft = Lifetime;
        DrawOffsetX = -22;
        DrawOriginOffsetY = -11;
    }

    public override bool? CanCutTiles() => false;
    public override bool CanHitPlayer(Player target) =>
        ForestStory.Exploring && ForestWorld.Cursed && ForestFoe.Exposed(target.Center);
    public override Color? GetAlpha(Color lightColor) => Color.White;

    public override void AI()
    {
        if (!ForestStory.Exploring || !ForestWorld.Cursed ||
            Projectile.Center.X is > 620 * 16 and < 780 * 16 && ForestGarden.Playing)
        {
            Projectile.Kill();
            return;
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Main.netMode == NetmodeID.Server)
            return;
        Lighting.AddLight(Projectile.Center, .66f, .08f, .22f);
        Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted, -Projectile.velocity * .08f,
            70, new Color(255, 105, 128)).noGravity = true;
    }
}
