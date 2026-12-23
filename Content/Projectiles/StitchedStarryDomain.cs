using System;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

/// <summary>Shares the Grand Encore ring, starfall and tether. Only the full domain activates FerStarrySky.</summary>
public sealed class StitchedStarryDomain : PlayerStarryDomain
{
    public new const int DurationTicks = 300;
    public new const float DomainRadius = 210f;
    protected override int Lifetime => DurationTicks;
    protected override float Radius => DomainRadius;
    protected override int MeteorRainInterval => 30;
    protected override float MeteorDetectRange => 720f;
    protected override int MeteorType => ModContent.ProjectileType<StitchedStarlightStream>();

    protected override StarryEncorePlayer State(Player owner) => owner.GetModPlayer<StitchedStarlightPlayer>();

    protected override Vector2 MeteorOffset()
    {
        // Advance by the golden angle on each beat, independent of the client's cosmetic RNG.
        float phase = (Projectile.ai[1] / MeteorRainInterval + Projectile.owner) * 2.399963f;
        return new Vector2(240f * MathF.Cos(phase), -460f + 80f * MathF.Sin(phase));
    }

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers || !Projectile.TryGetOwner(out Player owner) || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        // SyncProjectile carries ai[] but not timeLeft. Late joiners should see only the remaining sky.
        int age = (int)Projectile.ai[1];
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, Math.Max(1, DurationTicks - age));
        Projectile.localAI[1] = Math.Min(1f, age * 0.032f);
        Projectile.ai[1]++;
        base.AI();
    }
}
