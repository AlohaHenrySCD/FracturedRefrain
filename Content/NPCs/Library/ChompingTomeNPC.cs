using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.Items.Materials;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Library;

public sealed class ChompingTomeNPC : LibraryEnemy
{
    public override void SetDefaults()
    {
        Setup(48, 34, 540, 58, 42);
        NPC.knockBackResist = 0.12f;
        NPC.value = Item.buyPrice(silver: 45);
    }

    public override void AI()
    {
        Player player = Target();
        if (NPC.ai[0] == 0)
        {
            NPC.velocity.X = 0;
            if (!Authority || (!NPC.justHit && !NPC.WithinRange(player.Center, 280)))
                return;
            NPC.ai[0] = 1;
            NPC.netUpdate = true;
        }
        if (NPC.ai[1] > 0)
            NPC.ai[1]--;
        if (NPC.velocity.Y != 0)
            return;
        NPC.velocity.X *= 0.8f;
        if (NPC.ai[1] == 0)
        {
            NPC.velocity = new Vector2(MathHelper.Clamp((player.Center.X - NPC.Center.X) / 22, -13, 13),
                MathHelper.Clamp((player.Center.Y - NPC.Center.Y) / 28 - 6, -13, -5));
            NPC.ai[1] = 55;
            if (Authority)
                NPC.netUpdate = true;
        }
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => NPC.ai[0] > 0;

    public override bool? CanFallThroughPlatforms() => NPC.ai[0] == 0 ? false : base.CanFallThroughPlatforms();

    public override void FindFrame(int frameHeight) => NPC.frame.Y = NPC.ai[0] > 0 ? frameHeight : 0;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<ForbiddenGraphiteCore>()));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<ChewedPage>(), 1, 3, 5));
    }
}
