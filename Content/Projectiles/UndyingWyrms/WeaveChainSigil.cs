using System;
using System.Collections.Generic;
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

public sealed class WeaveChainSigil : WyrmPlayerShot
{
    private const float ChainRange = 360f;
    private const int MaxLinks = 3;
    private readonly List<int> linkedTargets = new(MaxLinks);

    public override void SetDefaults() => Defaults(48, 360, DamageClass.Magic, 18);

    public override bool? CanDamage() => false;

    public override void AI()
    {
        if (Projectile.localAI[0] == 0)
        {
            Projectile.localAI[0] = 1;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                EnforceMaxTwoSigils();
        }

        Projectile.velocity = Vector2.Zero;
        if (Main.netMode != NetmodeID.Server)
            Projectile.rotation += 0.045f;

        FindLinkedTargets();

        int timer = 361 - Projectile.timeLeft;
        if (Main.netMode != NetmodeID.MultiplayerClient && linkedTargets.Count > 0)
        {
            bool nova = timer % 90 == 0;
            bool tick = timer % 16 == 0;
            if (tick || nova)
            {
                foreach (int idx in linkedTargets)
                {
                    NPC n = Main.npc[idx];
                    if (!n.active || !n.CanBeChasedBy(Projectile))
                        continue;
                    int dmg = nova ? (int)(Projectile.damage * 1.65f) : (int)(Projectile.damage * 0.58f);
                    Strike(n, dmg, nova ? 4f : 0f, nova && Main.rand.NextBool(4));
                    n.AddBuff(BuffID.ShadowFlame, 180);
                }
            }
        }

        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(Projectile.Center, WyrmArt.Soul(2).ToVector3() * 0.65f);
            if (timer % 90 == 0 && linkedTargets.Count > 0)
            {
                SoundEngine.PlaySound(SoundID.Item105 with { Volume = 0.55f, Pitch = 0.25f }, Projectile.Center);
                WyrmArt.Burst(Projectile.Center, WyrmArt.Soul(2), 14);
            }
        }
    }

    private void EnforceMaxTwoSigils()
    {
        int count = 0;
        int oldest = -1;
        int minTimeLeft = int.MaxValue;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.type != Type || p.owner != Projectile.owner)
                continue;
            count++;
            if (p.whoAmI != Projectile.whoAmI && p.timeLeft < minTimeLeft)
            {
                minTimeLeft = p.timeLeft;
                oldest = p.whoAmI;
            }
        }
        if (count > 2 && oldest >= 0)
        {
            Projectile previous = Main.projectile[oldest];
            previous.Kill();
            // Vanilla only broadcasts Kill on the owning client. The server enforces this limit.
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.KillProjectile, number: previous.identity, number2: previous.owner);
        }
    }

    private void FindLinkedTargets()
    {
        linkedTargets.Clear();
        for (int pick = 0; pick < MaxLinks; pick++)
        {
            int bestIdx = -1;
            float bestDist = ChainRange;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (!n.CanBeChasedBy(Projectile) || linkedTargets.Contains(n.whoAmI))
                    continue;
                float d = Vector2.Distance(Projectile.Center, n.Center);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestIdx = n.whoAmI;
                }
            }
            if (bestIdx < 0)
                break;
            linkedTargets.Add(bestIdx);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        int timer = 360 - Projectile.timeLeft;
        Color soul = WyrmArt.Soul(2);
        float fade = Math.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float pulse = 0.85f + 0.15f * MathF.Sin(timer * 0.14f);

        foreach (int idx in linkedTargets)
        {
            NPC n = Main.npc[idx];
            if (!n.active)
                continue;
            WyrmArt.Line(Main.spriteBatch, Projectile.Center, n.Center, soul * (0.45f * fade), 8f);
            WyrmArt.Line(Main.spriteBatch, Projectile.Center, n.Center, Color.White * (0.8f * fade), 2.5f);
        }

        if (timer >= 90 && timer % 90 < 16 && linkedTargets.Count > 0)
        {
            float ringT = (timer % 90) / 16f;
            WyrmArt.Arc(Main.spriteBatch, Projectile.Center, 28f + ringT * 140f, soul * ((1f - ringT) * fade), 4f);
        }

        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White * fade,
            Projectile.rotation, tex.Size() * 0.5f, pulse, SpriteEffects.None, 0);
        return false;
    }
}
