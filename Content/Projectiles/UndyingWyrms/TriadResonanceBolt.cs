using System;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class TriadResonanceBolt : WyrmPlayerShot
{
    private bool IsArc => Projectile.ai[0] >= 2.5f;
    private int Soul => Math.Clamp((int)Projectile.ai[0], 0, 2);

    public override bool ShouldUpdatePosition() => !IsArc;
    public override bool? CanDamage() => IsArc ? false : null;

    public override void SetDefaults()
    {
        Defaults(24, 90, DamageClass.Generic, 12);
        Projectile.penetrate = 1;
    }

    public override void AI()
    {
        if (IsArc)
        {
            if (Projectile.localAI[0] == 0)
            {
                Projectile.localAI[0] = 1;
                Projectile.timeLeft = 14;
                if (Main.netMode != NetmodeID.Server)
                {
                    Color color = WyrmArt.Soul(2);
                    Vector2 end = Projectile.Center + Projectile.velocity;
                    for (int i = 1; i < 24; i++)
                    {
                        Vector2 pos = Vector2.Lerp(Projectile.Center, end, i / 24f) + Main.rand.NextVector2Circular(4, 4);
                        Dust.NewDustPerfect(pos, DustID.TintableDustLighted, Vector2.Zero, 30, color, 1.35f).noGravity = true;
                    }
                }
            }
            return;
        }

        int targetIdx = (int)Projectile.ai[1] - 1;
        NPC target = (uint)targetIdx < Main.maxNPCs && Main.npc[targetIdx].active && Main.npc[targetIdx].CanBeChasedBy(Projectile)
            ? Main.npc[targetIdx]
            : Nearest(Projectile.Center, 720f);

        if (target != null)
        {
            Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * (Soul == 1 ? 26f : 22f);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.16f);
        }

        if (Main.netMode != NetmodeID.Server)
            Projectile.rotation += 0.25f;
        Glow(WyrmArt.Soul(Soul));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (Soul == 0)
        {
            // Crimson: explosive cinder burst around target
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.whoAmI == target.whoAmI || !n.CanBeChasedBy(Projectile) || !n.WithinRange(target.Center, 160f))
                    continue;
                Strike(n, (int)(Projectile.damage * 0.8f), 4f);
                n.AddBuff(BuffID.Daybreak, 180);
            }
            target.AddBuff(BuffID.Daybreak, 240);
        }
        else if (Soul == 1)
        {
            // Viridian: split 2 corrosive homing fangs
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 vel = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(i * 0.6f) * 18f;
                int id = Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, vel,
                    ModContent.ProjectileType<BlightScytheArrow>(), (int)(Projectile.damage * 0.55f),
                    2f, Main.myPlayer, 1f, 0f, User + 1);
                ApplyUserStats(id, DamageClass.Generic);
            }
            target.AddBuff(BuffID.CursedInferno, 240);
        }
        else
        {
            // Violet: soul-chain shock jump to up to 2 nearby enemies with synced visual arcs
            int jumps = 0;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n.whoAmI == target.whoAmI || !n.CanBeChasedBy(Projectile) || !n.WithinRange(target.Center, 300f))
                    continue;
                Vector2 span = n.Center - target.Center;
                Strike(n, (int)(Projectile.damage * 0.9f), 2f);
                n.AddBuff(BuffID.ShadowFlame, 240);
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, span,
                    Type, 0, 0f, Main.myPlayer, 3f);
                if (++jumps >= 2)
                    break;
            }
            target.AddBuff(BuffID.ShadowFlame, 240);
        }
    }

    // Secondary shots are server owned, so remote clients receive the kill, not OnHitNPC.
    public override void OnKill(int timeLeft)
    {
        if (IsArc || Main.netMode == NetmodeID.Server || timeLeft <= 0)
            return;
        Color color = WyrmArt.Soul(Soul);
        WyrmArt.Burst(Projectile.Center, color, Soul == 0 ? 32 : 16);
        SoundEngine.PlaySound(SoundID.Item74 with { Volume = 0.65f, Pitch = Soul * 0.2f }, Projectile.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (IsArc)
        {
            float fade = Math.Clamp(Projectile.timeLeft / 14f, 0f, 1f);
            Vector2 end = Projectile.Center + Projectile.velocity;
            WyrmArt.Line(Main.spriteBatch, Projectile.Center, end, WyrmArt.Soul(2) * (0.75f * fade), 7f);
            WyrmArt.Line(Main.spriteBatch, Projectile.Center, end, Color.White * (0.9f * fade), 2.5f);
            return false;
        }
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Color color = WyrmArt.Soul(Soul);
        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, color,
            Projectile.rotation, tex.Size() * 0.5f, 1.25f, SpriteEffects.None, 0);
        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White * 0.75f,
            -Projectile.rotation, tex.Size() * 0.5f, 0.7f, SpriteEffects.None, 0);
        return false;
    }
}
