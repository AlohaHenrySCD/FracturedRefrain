using FracturedRefrain.Content.Buffs;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public sealed class LoongWhipTagNPC : GlobalNPC
{
    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (!projectile.npcProj && !projectile.trap && projectile.IsMinionOrSentryRelated && npc.HasBuff<LoongWhipTagBuff>())
            modifiers.FlatBonusDamage += 7 * ProjectileID.Sets.SummonTagDamageMultiplier[projectile.type];
    }
}
