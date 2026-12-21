using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Projectiles.Library;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Library;

public sealed class OrigamiWraithNPC : LibraryEnemy
{
    public override void SetDefaults()
    {
        Setup(30, 40, 135, 28, 14, true);
        NPC.noTileCollide = true;
    }

    public override void AI()
    {
        Player player = Target();
        Vector2 destination = player.Center - new Vector2(NPC.direction * 230, 130);
        NPC.velocity = Vector2.Lerp(NPC.velocity, (destination - NPC.Center).SafeNormalize(Vector2.Zero) * 4.5f, 0.055f);
        NPC.ai[0]++;
        if (NPC.ai[0] == 85)
            Shoot<PaperShurikenProj>(NPC.DirectionTo(player.Center) * 9, 15);
        if (NPC.ai[0] >= 170)
        {
            NPC.ai[0] = 0;
            Shoot<OverdueStampProj>(NPC.DirectionTo(player.Center) * 6, 13);
        }
    }

    public override void FindFrame(int frameHeight) => NPC.frame.Y = NPC.ai[0] % 85 > 60 ? frameHeight : 0;

    public override void ModifyNPCLoot(NPCLoot npcLoot) =>
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OrigamiCardstock>(), 1, 1, 3));
}
