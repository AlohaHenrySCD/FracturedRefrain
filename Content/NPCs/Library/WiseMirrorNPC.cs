using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Projectiles.Library;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Library;

public sealed class WiseMirrorNPC : LibraryEnemy
{
    public override void SetDefaults() => Setup(36, 46, 170, 25, 18, true);

    // Lock the facing for a full charge cycle so a player can get behind the glass.
    public override void AI()
    {
        Player player = Target();
        if (NPC.ai[2] == 0 || NPC.ai[0] == 0)
            NPC.ai[2] = NPC.direction;
        NPC.spriteDirection = (int)NPC.ai[2];
        Vector2 goal = player.Center - new Vector2(NPC.ai[2] * 300, 90);
        NPC.velocity = Vector2.Lerp(NPC.velocity, (goal - NPC.Center).SafeNormalize(Vector2.Zero) * 3.2f, 0.035f);
        if (NPC.ai[1] > 0)
            NPC.ai[1]--;
        if (Authority && NPC.ai[1] == 0)
        {
            Rectangle face = NPC.Hitbox;
            face.Inflate(8, 2);
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (!face.Intersects(p.Hitbox) || !CanDeflect(p))
                    continue;
                Vector2 reflected = -p.velocity.SafeNormalize(Vector2.UnitX) * 10;
                p.Kill();
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.KillProjectile, -1, -1, null, p.identity, p.owner);
                // Return a server-owned ray, never turn player-owned AI into a hostile projectile.
                Shoot<MirrorBeamProj>(reflected, 14);
                NPC.ai[1] = 105;
                NPC.netUpdate = true;
                break;
            }
        }
        if (++NPC.ai[0] > 115 && Main.netMode != NetmodeID.Server)
            Lighting.AddLight(NPC.Center, 0.2f, 0.8f, 0.9f);
        if (NPC.ai[0] >= 155)
        {
            if ((player.Center.X - NPC.Center.X) * NPC.ai[2] > 0)
                Shoot<MirrorBeamProj>(NPC.DirectionTo(player.Center) * 13, 18);
            NPC.ai[0] = 0;
            if (Authority)
                NPC.netUpdate = true;
        }
    }

    private bool CanDeflect(Projectile p) => NPC.ai[1] == 0 && p.friendly && !p.hostile && !p.npcProj &&
        !p.minion && !p.sentry && p.damage > 0 && p.maxPenetrate == 1 && p.penetrate == 1 &&
        !p.CountsAsClass(DamageClass.Melee) && p.velocity.X * NPC.ai[2] < 0 &&
        (p.Center.X - NPC.Center.X) * NPC.ai[2] >= 0;

    public override bool? CanBeHitByProjectile(Projectile projectile) => CanDeflect(projectile) ? false : null;

    public override void FindFrame(int frameHeight) => NPC.frame.Y = NPC.ai[0] > 115 ? frameHeight : 0;

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<ChewedPage>(), 1, 1, 2));
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OrigamiCardstock>(), 2));
    }
}
