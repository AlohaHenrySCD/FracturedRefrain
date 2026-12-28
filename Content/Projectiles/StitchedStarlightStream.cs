using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedStarlightStream : PlayerStarryStream
{
    protected override float HomingRange => 720f;
    protected override float TurnRate => Projectile.localAI[0] < 8f ? 0.095f : 0.19f;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Projectile.owner != Main.myPlayer || !target.GetGlobalNPC<NightWatchMark>().Active)
            return;

        modifiers.ArmorPenetration += 45;
        // The wave already includes Generic. Apply only the summon-specific bonus.
        modifiers.SourceDamage = modifiers.SourceDamage.CombineWith(Main.player[Projectile.owner].GetDamage(DamageClass.Summon));
    }

    public override void AI()
    {
        // Skip the full-volume splash cue and radial dust burst for observers.
        if (Projectile.owner != Main.myPlayer && Projectile.ai[0] >= 1)
            Projectile.localAI[1] = 1;
        base.AI();
        if (Projectile.owner != Main.myPlayer || Projectile.ai[1] < 1 ||
            !Main.player[Projectile.owner].GetModPlayer<StitchedStarlightPlayer>().HasActiveDomain())
            return;

        var area = Projectile.Hitbox;
        ModifyDamageHitbox(ref area);
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Projectile.owner && p.ModProjectile is StitchedKalton companion && area.Intersects(p.Hitbox))
                companion.Detonate();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        bool mine = Projectile.owner == Main.myPlayer;
        Vector2 center = Projectile.Center - Main.screenPosition;
        Color tint = new(112, 224, 255, 96);
        if (Projectile.ai[0] < 1)
        {
            if (mine)
                return base.PreDraw(ref lightColor);
            if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D trail))
                Main.EntitySpriteDraw(trail, center, null, tint * .42f, Projectile.rotation,
                    new Vector2(trail.Width, trail.Height * .5f), new Vector2(52, 6) / trail.Size(), SpriteEffects.None);
            return false;
        }

        float life = MathHelper.Clamp(Projectile.timeLeft / 16f, 0f, 1f);
        if (mine)
        {
            var area = Projectile.Hitbox;
            ModifyDamageHitbox(ref area);
            Color cyan = new(42, 178, 245, 96);
            Color core = Projectile.ai[1] >= 1 ? new Color(255, 224, 128, 96) : cyan;
            StitchedStardust.DrawImpact(center, area.Width * .5f, life, cyan, core,
                (1f - life) * MathHelper.Pi * 1.05f + Projectile.identity, isWave: true);
        }
        else if (ModVfxAssets.TryGet(ModVfxAssets.EnergyBeam, out Texture2D beam))
        {
            // Split each 128px axis so the faded ends meet at the hit.
            Vector2 origin = new(0f, beam.Height * .5f);
            Vector2 scale = new Vector2(64, 4) / beam.Size();
            for (int i = 0; i < 8; i++)
                Main.EntitySpriteDraw(beam, center, null, tint * (.16f * life),
                    i * MathHelper.PiOver4, origin, scale, SpriteEffects.None);
        }
        return false;
    }

    protected override NPC FindHomingTarget()
    {
        if (Projectile.owner != Main.myPlayer)
        {
            int slot = (int)Projectile.ai[2] - 1;
            return (uint)slot < Main.maxNPCs && Main.npc[slot].active ? Main.npc[slot] : null;
        }

        NPC target = base.FindHomingTarget();
        int next = target == null ? 0 : target.whoAmI + 1;
        if (Projectile.ai[2] != next)
        {
            Projectile.ai[2] = next;
            Projectile.netUpdate = true;
        }
        return target;
    }
}
