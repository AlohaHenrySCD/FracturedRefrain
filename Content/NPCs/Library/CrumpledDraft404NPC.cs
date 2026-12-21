using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.Items.Materials;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Library;

public sealed class CrumpledDraft404NPC : LibraryEnemy
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        NPCID.Sets.NeedsExpertScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        Setup(28, 28, 260, 0, 10);
        NPC.rarity = 2;
    }

    public override void AI()
    {
        Target();
        NPC.rotation += NPC.velocity.X / 28f;
        if (NPC.velocity.Y == 0)
        {
            NPC.velocity = new Vector2(-NPC.direction * 9, -8);
            if (Authority)
                NPC.netUpdate = true;
        }
        if (NPC.collideX)
            NPC.velocity.X = -NPC.oldVelocity.X;
        if (++NPC.ai[0] >= 1200 && Authority)
        {
            NPC.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
        }
    }

    public override void FindFrame(int frameHeight) => NPC.frame.Y = NPC.ai[0] > 900 ? frameHeight : 0;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<ChewedPage>(), 1, 12, 16));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OrigamiCardstock>(), 1, 8, 12));
        npcLoot.Add(ItemDropRule.ByCondition(new LibraryCoreUnlocked(), ModContent.ItemType<ForbiddenGraphiteCore>(), 1, 4, 5));
    }
}
