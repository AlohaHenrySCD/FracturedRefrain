using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.AzureLoong;

public sealed class AzureLoongClawHitbox : ModNPC
{
    private AzureLoong Head => LoongOwner.Head(NPC.ai[0], NPC.ai[1]);

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
        // The claw deals no contact damage, so tML would skip its scaling hook.
        NPCID.Sets.NeedsExpertScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 48;
        NPC.height = 40;
        NPC.lifeMax = 1100;
        NPC.damage = 0;
        NPC.defense = 8;
        NPC.knockBackResist = NPC.npcSlots = NPC.value = 0;
        NPC.hide = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.dontTakeDamage = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit5;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // The claw's own multiplier targets 2244 / 2992 HP in solo Master / Legendary.
        NPC.lifeMax = (int)(NPC.lifeMax * 0.68f * balance);
    }

    public override bool CheckActive() => false;

    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
    {
        if (Head is { PalmReady: true, Planted: true, ClawBroken: false })
        {
            scale = 0.85f;
            return true;
        }
        return false;
    }

    public override void AI()
    {
        if (Head is not { ClawBroken: false } dragon)
        {
            NPC.dontTakeDamage = true;
            LoongOwner.Retire(NPC);
            return;
        }
        // Keep the server position while a late joiner is still waiting for the first pose.
        if (!dragon.PalmReady)
        {
            NPC.dontTakeDamage = true;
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
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Head?.BreakClaw();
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
