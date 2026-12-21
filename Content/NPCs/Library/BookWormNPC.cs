using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Projectiles.Library;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Library;

public sealed class BookWormNPC : LibraryEnemy
{
    // ai[0] shell time, ai[1] recovery, ai[2] 0 parent, 1 has rung, 2 hatchling.
    public override void SetDefaults() => Setup(42, 28, 180, 30, 34);

    public override void AI()
    {
        Target();
        if (NPC.ai[2] == 2 && NPC.localAI[1] == 0)
        {
            NPC.localAI[1] = 1;
            NPC.scale *= 0.65f;
            Vector2 bottom = NPC.Bottom;
            NPC.width = 28;
            NPC.height = 18;
            NPC.Bottom = bottom;
        }
        if (Authority && NPC.life <= NPC.lifeMax / 2 && NPC.ai[2] == 0)
        {
            NPC.ai[2] = 1;
            NPC.netUpdate = true;
            int count = Main.rand.Next(1, 3);
            for (int i = 0; i < count; i++)
            {
                int id = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Bottom.Y, Type, ai2: 2);
                if (id < Main.maxNPCs)
                {
                    NPC child = Main.npc[id];
                    child.life = child.lifeMax / 3;
                    child.velocity = new Vector2(i == 0 ? -3 : 3, -5);
                    child.netUpdate = true;
                }
            }
        }
        if (Main.netMode != NetmodeID.Server && NPC.ai[2] == 1 && NPC.localAI[0] == 0)
        {
            SoundEngine.PlaySound(SoundID.Item35, NPC.Center);
            NPC.localAI[0] = 1;
        }
        if (NPC.ai[1] > 0)
            NPC.ai[1]--;
        if (Authority && NPC.justHit && NPC.ai[1] == 0)
        {
            NPC.ai[0] = 54;
            NPC.ai[1] = 175;
            NPC.netUpdate = true;
            for (int i = -2; i <= 2; i++)
                Shoot<LibraryPageProj>(new Vector2(0, -6).RotatedBy(i * 0.63f), 14, 1);
        }
        if (NPC.ai[0] > 0)
        {
            NPC.ai[0]--;
            NPC.velocity.X *= 0.7f;
            return;
        }
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, NPC.direction * 1.45f, 0.08f);
        if (NPC.collideX && NPC.velocity.Y == 0)
            NPC.velocity.Y = -5f;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (NPC.ai[0] > 0)
            modifiers.FinalDamage *= 0.2f;
    }

    public override void FindFrame(int frameHeight) => NPC.frame.Y = NPC.ai[0] > 0 ? frameHeight : 0;

    public override void ModifyNPCLoot(NPCLoot npcLoot) =>
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<ChewedPage>(), 1, 1, 3));
}
