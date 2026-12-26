using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// The same leaves change direction as the last carrier washes off the curse.
public sealed class DriftingMaple : ModDust
{
    internal static void Scatter()
    {
        Vector2 at = Main.screenPosition + new Vector2(Main.rand.Next(Main.screenWidth), Main.rand.Next(Main.screenHeight));
        Point p = at.ToTileCoordinates();
        if (p.Y < ForestMap.Canopy - 50 || p.Y >= ForestMap.Floor ||
            !WorldGen.InWorld(p.X, p.Y) || WorldGen.SolidTile(p.X, p.Y))
            return;
        Dust.NewDustPerfect(at, ModContent.DustType<DriftingMaple>());
    }

    public override void OnSpawn(Dust dust)
    {
        dust.frame = new Rectangle(0, Main.rand.Next(3) * 14, 16, 14);
        dust.rotation = Main.rand.NextFloat(MathHelper.TwoPi);
        dust.velocity = new Vector2(Main.rand.NextFloat(.6f, 1.2f), 0);
        dust.alpha = 0;
    }

    public override bool Update(Dust dust)
    {
        if (!ForestWorld.Active || ForestWorld.Fighting || ++dust.alpha >= 200)
        {
            dust.active = false;
            return false;
        }
        float wave = MathF.Sin(dust.alpha * .045f + dust.dustIndex);
        float drift = ForestWorld.Cursed ? -1 : 1;
        dust.velocity.Y = MathHelper.Lerp(dust.velocity.Y, drift * (1.1f + .38f * wave), .09f);
        dust.position += dust.velocity + Vector2.UnitX * (wave * 1.6f);
        dust.rotation += (.025f + wave * .035f) * drift;
        return false;
    }

    public override Color? GetAlpha(Dust dust, Color lightColor)
    {
        Color leaf = ForestWorld.Cursed ? new Color(212, 146, 255) : new Color(255, 172, 62);
        float fade = Math.Min(1, Math.Min(dust.alpha, 200 - dust.alpha) / 36f);
        return Color.Lerp(leaf, lightColor, .22f) * (.8f * fade);
    }
}
