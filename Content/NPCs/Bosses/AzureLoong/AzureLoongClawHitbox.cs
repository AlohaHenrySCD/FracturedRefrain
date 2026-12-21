using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.AzureLoong;

public sealed class AzureLoongClawHitbox : ModNPC
{
    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 40;
        NPC.lifeMax = 1100;
        NPC.defense = 8;
        NPC.knockBackResist = NPC.npcSlots = NPC.value = 0;
        NPC.hide = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.dontTakeDamage = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit5;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // Independent claw HP (~2.2k Master solo, ~3.0k Legendary solo).
        NPC.lifeMax = (int)(NPC.lifeMax * 0.68f * balance * bossAdjustment);
    }

    public override bool CheckActive() => false;

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
    {
        NPC head = Main.npc[(int)NPC.ai[0]];
        if (head.active && head.ModNPC is AzureLoong dragon && dragon.Planted && !dragon.ClawBroken)
        {
            scale = 0.85f;
            return true;
        }
        return false;
    }

    public override void AI()
    {
        NPC head = Main.npc[(int)NPC.ai[0]];
        if (!head.active || head.ModNPC is not AzureLoong { Fighting: true } dragon || dragon.ClawBroken)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.active = false;
                NPC.netUpdate = true;
            }
            return;
        }
        NPC.width = dragon.Charged ? 57 : 48;
        NPC.height = dragon.Charged ? 47 : 40;
        NPC.Center = dragon.Palm;
        bool invulnerable = !dragon.Planted;
        if (NPC.dontTakeDamage != invulnerable)
        {
            NPC.dontTakeDamage = invulnerable;
            NPC.netUpdate = true;
        }
    }

    public override void OnKill()
    {
        NPC head = Main.npc[(int)NPC.ai[0]];
        if (head.active && head.ModNPC is AzureLoong dragon)
            dragon.BreakClaw();
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server || NPC.life > 0)
            return;
        for (int i = 0; i < 18; i++)
        {
            Vector2 vel = (i * MathHelper.TwoPi / 18f).ToRotationVector2() * Main.rand.NextFloat(2.5f, 6.5f);
            Dust.NewDustPerfect(NPC.Center, i % 2 == 0 ? DustID.Electric : DustID.Smoke, vel, Scale: 1.2f).noGravity = true;
        }
    }
}
