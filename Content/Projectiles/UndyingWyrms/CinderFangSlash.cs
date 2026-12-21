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

public sealed class CinderFangSlash : WyrmPlayerShot
{
    private bool IsLunge => Projectile.ai[0] > 0.5f;

    public override void SetDefaults() => Defaults(44, 48, DamageClass.Melee, 10);

    public override void AI()
    {
        if (Projectile.localAI[0] == 0)
        {
            Projectile.localAI[0] = 1;
            if (IsLunge)
                Projectile.penetrate = 1;
            if (!IsLunge && Main.netMode != NetmodeID.MultiplayerClient && (uint)User < Main.maxPlayers &&
                Main.player[User].GetModPlayer<TriadSoulCorePlayer>().ThirdSwing())
            {
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector2 side = dir.RotatedBy(i * 0.24f) * 23f;
                    int id = Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, side, Type,
                        (int)(Projectile.damage * 0.9f), Projectile.knockBack, Main.myPlayer, 1f, 0f, User + 1);
                    ApplyUserStats(id, DamageClass.Melee);
                }
                if (Main.netMode != NetmodeID.Server)
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.2f }, Projectile.Center);
            }
        }

        if (IsLunge)
        {
            NPC target = Nearest(Projectile.Center, 720f);
            if (target != null)
            {
                Vector2 desired = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 25f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.14f);
            }
        }
        else
        {
            Projectile.velocity *= 0.985f;
        }

        if (Main.netMode == NetmodeID.Server)
            return;
        Projectile.scale = IsLunge ? 1.28f : 1.05f;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Glow(WyrmArt.Soul(0));
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Daybreak, 180);
        if (Main.netMode != NetmodeID.Server)
            WyrmArt.Burst(target.Center, WyrmArt.Soul(0), IsLunge ? 10 : 6);
        if (!IsLunge || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        foreach (NPC n in Main.ActiveNPCs)
            if (n != target && n.CanBeChasedBy(Projectile) && n.WithinRange(target.Center, 105))
                Strike(n, Projectile.damage / 2, 3f);
    }

    public override void OnKill(int timeLeft)
    {
        if (IsLunge && Main.netMode != NetmodeID.Server)
            WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(0), 26);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        Color tint = Color.Lerp(WyrmArt.Soul(0), Color.White, IsLunge ? 0.35f : 0.15f) * fade;
        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, tint,
            Projectile.rotation, tex.Size() * 0.5f, Projectile.scale, SpriteEffects.None, 0);
        return false;
    }
}
