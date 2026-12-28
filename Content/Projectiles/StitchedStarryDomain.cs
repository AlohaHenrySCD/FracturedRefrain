using System;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedStarryDomain : PlayerStarryDomain
{
    public new const int DurationTicks = 300;
    public new const float DomainRadius = 210f;
    protected override int Lifetime => DurationTicks;
    protected override float Radius => DomainRadius;
    protected override StarryEncorePlayer State(Player owner) => owner.GetModPlayer<StitchedStarlightPlayer>();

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
        Projectile.Center = owner.Center;
        Projectile.localAI[0] = MathHelper.Clamp(Math.Min(age / 20f, Projectile.timeLeft / 25f), 0, 1);
    }
}
