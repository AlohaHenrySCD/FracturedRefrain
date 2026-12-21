using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.Items.Materials;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Library;

public sealed class OrigamiDragonNPC : LibraryEnemy
{
    public override void SetDefaults() => Setup(40, 24, 90, 36, 8, true);

    public override void AI()
    {
        Player player = Target();
        if (NPC.ai[0] > 0)
            NPC.ai[0]--;
        if (NPC.ai[0] > 136)
            return;

        if (Authority && NPC.ai[0] == 0)
        {
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                Vector2 offset = NPC.Center - p.Center;
                if (!p.friendly || p.hostile || p.damage <= 0 || offset.LengthSquared() > 140 * 140 ||
                    Vector2.Dot(offset, p.velocity) <= 0)
                    continue;
                NPC.velocity = new Vector2(-p.velocity.Y, p.velocity.X).SafeNormalize(Vector2.UnitY) * 10;
                NPC.ai[0] = 150;
                NPC.netUpdate = true;
                return;
            }
        }
        Vector2 glide = NPC.DirectionTo(player.Center) * 6.5f;
        glide.Y += 2.5f * (float)System.Math.Sin(++NPC.ai[1] / 20);
        NPC.velocity = Vector2.Lerp(NPC.velocity, glide, 0.08f);
        NPC.rotation = NPC.velocity.Y * NPC.direction * 0.045f;
    }

    public override bool? CanBeHitByProjectile(Projectile projectile) => NPC.ai[0] > 136 ? false : null;

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (NPC.HasBuff(BuffID.OnFire) || NPC.HasBuff(BuffID.OnFire3) || NPC.HasBuff(BuffID.CursedInferno) ||
            NPC.HasBuff(BuffID.Frostburn) || NPC.HasBuff(BuffID.Frostburn2) || NPC.HasBuff(BuffID.ShadowFlame))
            modifiers.FinalDamage *= 2;
    }

    public override void FindFrame(int frameHeight) => NPC.frame.Y = NPC.ai[0] > 136 ? frameHeight : 0;

    public override void ModifyNPCLoot(NPCLoot npcLoot) =>
        npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<OrigamiCardstock>(), 1, 1, 2));
}
