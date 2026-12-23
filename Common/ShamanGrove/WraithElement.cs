using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.ShamanGrove;

internal static class WraithElement
{
    internal static Color Tint(int element) => element switch
    {
        0 => new(114, 174, 255),
        1 => new(164, 249, 83),
        2 => new(215, 100, 255),
        _ => new(72, 255, 237)
    };

    internal static void Inflict(Player player, int element) => player.AddBuff(element switch
    {
        0 => BuffID.Frostburn,
        1 => BuffID.Poisoned,
        2 => BuffID.CursedInferno,
        _ => BuffID.Electrified
    }, element == 3 ? 80 : 150);

    internal static void Trail(Vector2 center, Vector2 velocity, int element, int count)
    {
        Color tint = Tint(element);
        Lighting.AddLight(center, tint.ToVector3() * .28f);
        Vector2 normal = velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
        for (int i = 0; i < count; i++)
        {
            float wave = System.MathF.Sin((Main.GameUpdateCount % 360 + i * 20) * .17f);
            Vector2 point = center - velocity * (i * .4f) + normal * wave * count * 2;
            Dust d = Dust.NewDustPerfect(point, DustID.RainbowTorch, -velocity * .15f + normal * wave,
                80, tint, 1.25f - i * .14f);
            d.noGravity = true;
        }
    }
}
