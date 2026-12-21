using System;
using System.IO;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.Claude;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.SkyAi.Claude;

public sealed class ClaudeMirror : SkyAiProjectile
{
    public override SkyAiKind Kind => SkyAiKind.Claude;
    private readonly byte[] hit = new byte[32];

    public override void SetStaticDefaults() => Main.projFrames[Type] = ClaudeArsenal.Count;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.aiStyle = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
    }

    protected override void OnSpawned(IEntitySource source, SkyAiSession session)
    {
        ApplyForm();
        Projectile.Center = Origin;
    }

    // SyncProjectile carries the top left after the server resized the projectile.
    protected override void ReadExtraProjectileAI(BinaryReader reader) => ApplyForm();

    private void ApplyForm()
    {
        if ((uint)Variant >= ClaudeArsenal.Count || Projectile.ai[2] != Variant)
        {
            Projectile.active = false;
            return;
        }
        var stats = ClaudeArsenal.Stats(Variant);
        Projectile.width = Projectile.height = stats.Size;
        Projectile.timeLeft = Math.Max(1, stats.Lifetime - Age);
        Projectile.frame = Variant;
    }

    public override void AI()
    {
        if ((uint)Variant >= ClaudeArsenal.Count || (uint)Age >= ClaudeArsenal.Stats(Variant).Lifetime)
        {
            Projectile.Kill();
            return;
        }
        Age++;
        Vector2? target = null;
        if (Variant == ClaudeArsenal.Seed && Age == ClaudeArsenal.SeedLock && Main.netMode != NetmodeID.MultiplayerClient)
            target = SkyAiEncounterSystem.IsMember(Target, Kind, EncounterId) ? Main.player[Target].Center :
                Projectile.Center + LockedVector;
        LockedVector = ClaudeArsenal.Advance(this, target);
    }

    public override bool? CanDamage() => Variant == ClaudeArsenal.Lance && Age <= ClaudeArsenal.LanceCharge ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        ClaudeArsenal.Colliding(this, targetHitbox);

    // Each victim resolves hostile hits locally. A seed sync must never reset this record.
    protected override bool AllowsHit(Player player) => (hit[player.whoAmI >> 3] & (1 << (player.whoAmI & 7))) == 0;

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        hit[target.whoAmI >> 3] |= (byte)(1 << (target.whoAmI & 7));

    public override bool PreDraw(ref Color lightColor)
    {
        ClaudeArsenal.Draw(this);
        return false;
    }
}
