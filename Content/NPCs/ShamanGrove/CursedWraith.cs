using System;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Projectiles.ShamanGrove;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.ShamanGrove;

internal sealed class CursedWraith : SwampEnemy
{
    private int Element => (int)NPC.ai[0];
    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 4;

    public override void SetDefaults()
    {
        NPC.width = 30;
        NPC.height = 36;
        NPC.aiStyle = -1;
        NPC.noTileCollide = NPC.noGravity = true;
        NPC.lifeMax = 490;
        NPC.defense = 28;
        NPC.damage = 38;
        NPC.knockBackResist = .36f;
        NPC.value = Item.buyPrice(silver: 9);
        NPC.HitSound = SoundID.NPCHit36;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    public override void OnSpawn(IEntitySource source)
    {
        base.OnSpawn(source);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            NPC.ai[0] = Main.rand.Next(4);
    }

    protected override void Hunt(Player target)
    {
        int tick = (int)++NPC.ai[1];
        Vector2 delta = target.Center - NPC.Center;
        Vector2 toward = delta.SafeNormalize(Vector2.UnitX);
        int turn = (NPC.whoAmI & 1) == 0 ? 1 : -1;
        if (tick < 70)
        {
            Vector2 approach = (delta - new Vector2(0, 104)).SafeNormalize(toward);
            NPC.velocity = Vector2.Lerp(NPC.velocity, approach.RotatedBy(.33 * turn) * 7, .066f);
            if (tick == 60 && Element >= 2 && Main.netMode != NetmodeID.MultiplayerClient &&
                delta.LengthSquared() is > 160 * 160 and < 700 * 700 &&
                Projectile.GetNextSlot() < Main.maxProjectiles)
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, toward * 5.6f,
                    ModContent.ProjectileType<WraithBolt>(), WraithBolt.RawDamage, 0, Main.myPlayer, Element, Side);
        }
        else if (tick < 90)
        {
            NPC.velocity *= .89f;
            if (tick == 89)
            {
                NPC.ai[2] = toward.ToRotation();
                Sync();
            }
        }
        else if (tick < 126)
        {
            float speed = Element switch
            {
                0 => MathHelper.Lerp(6, 16, (tick - 90) / 35f),
                1 => tick < 104 ? 15 : 8,
                _ => 11
            };
            NPC.velocity = (NPC.ai[2] + turn * (tick - 102) * .018f).ToRotationVector2() * speed;
        }
        else
        {
            NPC.velocity = Vector2.Lerp(NPC.velocity.RotatedBy(turn * .058), toward * 6, .045f);
            if (tick >= 176)
            {
                NPC.ai[1] = 0;
                Sync();
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo) => WraithElement.Inflict(target, Element);
    public override Color? GetAlpha(Color drawColor) => WraithElement.Tint(Element);

    protected override void Visuals()
    {
        NPC.rotation = NPC.velocity.X * .032f;
        WraithElement.Trail(NPC.Center, NPC.velocity, Element, NPC.ai[1] is >= 70 and < 126 ? 5 : 3);
        if (Element >= 2 && NPC.ai[1] is >= 40 and < 60)
        {
            Vector2 radius = (NPC.ai[1] * .4f).ToRotationVector2() * (60 - NPC.ai[1]);
            for (int sign = -1; sign <= 1; sign += 2)
                Dust.NewDustPerfect(NPC.Center + radius * sign, DustID.RainbowTorch,
                    -radius * sign * .12f, 0, WraithElement.Tint(Element), 1.5f).noGravity = true;
        }
        if (NPC.ai[1] == 70)
            SoundEngine.PlaySound(SoundID.Item8 with { Volume = .55f, Pitch = -.38f }, NPC.Center);
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode != NetmodeID.Server)
            NPC.frame.Y = frameHeight * ((int)(++NPC.frameCounter / 6) % 4);
    }
}
