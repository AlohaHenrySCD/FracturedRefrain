using System;
using System.Runtime.CompilerServices;
using FracturedRefrain.Common.Hardmode.Arsenal;
using FracturedRefrain.Common.Hardmode.ForgeArms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode;

// Purely local samples. Neither projectile.oldPos nor ai/localAI are shared with
// the renderer. Corrections and minion teleports must never draw across the map.
[Autoload(Side = ModSide.Client)]
public sealed class WeaponTrace : GlobalProjectile
{
    internal static readonly Color Surf = new(40, 190, 246);
    internal static readonly Color Frost = new(130, 237, 255);
    internal static readonly Color Arc = new(66, 169, 255);
    internal static readonly Color Brass = new(255, 165, 46);
    internal static readonly Color Flame = new(255, 82, 24);
    internal static readonly Color Iris = new(162, 102, 251);
    internal static readonly Color Jade = new(41, 217, 171);

    private const int Length = 9;
    [InlineArray(Length)]
    private struct History { private Vector2 first; }

    private History samples;
    private int count, head;
    public override bool InstancePerEntity => true;
    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        lateInstantiation && entity.ModProjectile is ArsenalShot or ForgeShot;

    // The incoming and returning parts of the same shot have different accents.
    private static Color Hue(Projectile p) => p.ModProjectile switch
    {
        TidalWave or TideGuard or ReelingHarpoon or TwinFish => Surf,
        GlacialFork or Iceberg or IceSkater => Frost,
        WarMachine or FactoryShell or GearBlade => Arc,
        Rivet => p.ai[0] == -2 ? Brass : Arc,
        MagneticPole => p.ai[0] == 0 ? Color.HotPink : Arc,
        CavalryRush => p.ai[0] == 1 ? Flame : Brass,
        HammerBlast or AncientQueen or AncientBee or Sunbeam or CornerLens => Brass,
        FilmFrame => p.timeLeft > 46 ? Brass : Frost,
        FilmCut or ShadowWound or OrganPipe => Iris,
        WatchingArrow or VanishingArrow or PaperDragon or DragonWhip or FolioCut or EditRegion => Jade,
        FolioReplay => Color.Wheat,
        _ => Flame
    };

    private static int Depth(Projectile p) => p.ModProjectile switch
    {
        TidalWave or IceSkater or TwinFish or GearBlade => Length,
        GlacialFork or CavalryRush or FolioReplay or FilmCut or FilmFrame or PaperDragon or WatchingArrow => 6,
        AncientQueen or PumpkinShade or Rivet or ReelingHarpoon or FactoryShell or VanishingArrow or FolioCut => 5,
        AncientBee or OrganPipe or Sunbeam or SlagRound or MoltenIron or BellowsFlame => 3,
        _ => 0
    };

    public override void PostAI(Projectile projectile)
    {
        if (Main.netMode == NetmodeID.Server || Depth(projectile) == 0) return;
        Vector2 center = projectile.Center;
        if (count > 0 && Vector2.DistanceSquared(samples[head], center) > 96 * 96) count = 0;
        head = (head + 1) % Length;
        samples[head] = center;
        count = Math.Min(count + 1, Length);
    }

    public override bool PreDraw(Projectile projectile, ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return true;
        AttackCues.Draw(projectile);
        int depth = Math.Min(count, Depth(projectile));
        if (depth == 0) return true;
        Color tint = Hue(projectile);
        if (projectile.ModProjectile is TwinFish)
        {
            // The hitboxes flank the minion's center on two mirrored figure eights.
            for (int sign = -1; sign <= 1; sign += 2)
                Ribbon(projectile, depth, sign < 0 ? Surf : Frost, 10, sign);
            return true;
        }

        float width = projectile.ModProjectile switch
        {
            TidalWave => 23 * projectile.scale,
            CavalryRush => 35,
            GearBlade => 12 * projectile.scale,
            FilmCut or PumpkinShade or AncientQueen or FolioReplay => 19,
            IceSkater or BellowsFlame or PaperDragon => 15,
            _ => 9
        };
        Ribbon(projectile, depth, tint, width, 0);
        return true;
    }

    private void Ribbon(Projectile p, int depth, Color color, float width, int fish)
    {
        int limit = Depth(p);
        float power = limit == 3 ? .32f : .48f;
        Vector2 next = p.Center;
        if (fish != 0) next += TwinFish.SwimOffset(p.ai[0]) * fish;
        for (int i = 0; i < depth; i++)
        {
            Vector2 past = samples[(head - i + Length) % Length];
            if (fish != 0) past += TwinFish.SwimOffset(p.ai[0] - i) * fish;
            Vector2 delta = next - past;
            if (delta.LengthSquared() > 96 * 96) break;
            float fade = 1 - i / (float)limit;
            if (delta.LengthSquared() >= 2)
            {
                // Slightly overlap tapered ends, including the outer bend of rapid turns.
                Beam(past - delta * .08f, next + delta * .08f, width * fade,
                    Color.Lerp(color, Color.White, .24f * fade * fade), fade * power);
                if (p.ModProjectile is TidalWave)
                {
                    Vector2 normal = new Vector2(-delta.Y, delta.X).SafeNormalize(Vector2.UnitY);
                    float wake = width * (.64f + (1 - fade) * .6f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 foam = normal * (wake * side);
                        Streak(past + foam, next + foam * .91f, 6 + width * .14f, Frost, fade * .55f);
                    }
                }
            }
            next = past;
        }
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.netMode == NetmodeID.Server || damageDone <= 0) return;
        // Clamp long-range segment and whip hits to the struck NPC, not the player.
        Vector2 point = Vector2.Clamp(projectile.Center, target.TopLeft, target.BottomRight);
        WeaponImpact.Emit(point, projectile.velocity, Hue(projectile), hit.Crit,
            projectile.ModProjectile is TidalWave or TwinFish or Iceberg or HammerBlast or LanternFlame or MagmaVent);
    }
}
