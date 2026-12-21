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

public sealed class BlightScytheArrow : WyrmPlayerShot
{
    private bool IsSecondary => Projectile.ai[0] > 0.5f && Projectile.ai[0] < 1.5f;
    private bool IsBoomerang => Projectile.ai[0] >= 1.5f;

    public override void SetDefaults() => Defaults(26, 78, DamageClass.Ranged, 10);

    public override void AI()
    {
        if (Projectile.localAI[0] == 0)
        {
            Projectile.localAI[0] = 1;
            if (!IsSecondary && !IsBoomerang && Main.netMode != NetmodeID.MultiplayerClient && (uint)User < Main.maxPlayers)
            {
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                float speed = Projectile.velocity.Length();
                for (int i = -1; i <= 1; i += 2)
                {
                    int id = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                        dir.RotatedBy(i * 0.11f) * speed, Type, (int)(Projectile.damage * 0.85f),
                        Projectile.knockBack, Main.myPlayer, 1f, 0f, User + 1);
                    ApplyUserStats(id, DamageClass.Ranged);
                }

                if (Main.player[User].GetModPlayer<TriadSoulCorePlayer>().FourthVolley())
                {
                    int id = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center,
                        dir * (speed * 1.25f), Type, (int)(Projectile.damage * 1.45f),
                        Projectile.knockBack * 1.3f, Main.myPlayer, 2f, 0f, User + 1);
                    ApplyUserStats(id, DamageClass.Ranged);
                    if (Main.netMode != NetmodeID.Server)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.25f }, Projectile.Center);
                }
            }

            if (!IsBoomerang)
                Projectile.penetrate = 3;
            else
                Projectile.timeLeft = 110;
        }

        if (IsBoomerang)
        {
            if (Main.netMode != NetmodeID.Server)
            {
                Projectile.scale = 1.9f;
                Projectile.rotation += 0.42f;
            }
            if (Projectile.timeLeft < 72 && (uint)User < Main.maxPlayers && Main.player[User].active)
            {
                Vector2 home = Main.player[User].Center - Projectile.Center;
                if (home.Length() < 40f && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    Projectile.Kill();
                    return;
                }
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, home.SafeNormalize(Vector2.UnitX) * 26f, 0.12f);
            }
            else
            {
                NPC target = Nearest(Projectile.Center, 540f);
                if (target != null)
                {
                    Vector2 seek = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 23f;
                    Projectile.velocity = Vector2.Lerp(Projectile.velocity, seek, 0.08f);
                }
            }
        }
        else
        {
            if (Main.netMode != NetmodeID.Server)
                Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
            NPC target = Nearest(Projectile.Center, 360f);
            if (target != null && Projectile.timeLeft < 66)
            {
                Vector2 seek = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * Projectile.velocity.Length();
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, seek, 0.07f);
            }
        }

        Glow(WyrmArt.Soul(1));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.CursedInferno, 240);
        if (Main.netMode != NetmodeID.Server)
            WyrmArt.Burst(target.Center, WyrmArt.Soul(1), IsBoomerang ? 10 : 5);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        IsBoomerang ? WyrmArt.Band(targetHitbox, Projectile.Center, 0, 76) : null;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        float fade = Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        Color tint = Color.Lerp(WyrmArt.Soul(1), Color.White, IsBoomerang ? 0.35f : 0.15f) * fade;
        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, tint,
            Projectile.rotation, tex.Size() * 0.5f, Projectile.scale, SpriteEffects.None, 0);
        return false;
    }
}
