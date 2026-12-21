using System;
using FracturedRefrain.Content.Buffs;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public sealed class UndyingTriadMarkNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private int breakCooldown;
    private bool inBreak;

    internal static NPC Body(NPC n) => (uint)n.realLife < Main.maxNPCs ? Main.npc[n.realLife] : n;

    private static int Mark(int soul) => soul switch
    {
        0 => ModContent.BuffType<CinderMarkBuff>(),
        1 => ModContent.BuffType<BlightMarkBuff>(),
        _ => ModContent.BuffType<WeaveMarkBuff>()
    };

    public override void PostAI(NPC npc)
    {
        if (breakCooldown > 0)
            breakCooldown--;
    }

    internal static void Apply(NPC target, Player owner, DamageClass damageClass, int soul)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC body = Body(target);
        if (!body.active || body.life <= 0 || body.friendly || body.dontTakeDamage)
            return;
        body.AddBuff(Mark(soul), 480, quiet: true);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.NPCBuffs, number: body.whoAmI);
        TryTriggerBreak(body, owner, damageClass);
    }

    public static void TryTriggerBreak(NPC target, Player owner, DamageClass damageClass)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !owner.active || owner.dead)
            return;
        target = Body(target);
        var state = target.GetGlobalNPC<UndyingTriadMarkNPC>();
        if (state.inBreak || state.breakCooldown != 0 || !target.active || target.friendly ||
            target.immortal || target.life <= 0 || target.dontTakeDamage)
            return;

        int count = 0;
        for (int i = 0; i < 3; i++)
            if (target.HasBuff(Mark(i)))
                count++;
        if (count < 2)
            return;

        state.inBreak = true;
        state.breakCooldown = 90;
        try
        {
            for (int i = 0; i < 3; i++)
            {
                int slot = target.FindBuffIndex(Mark(i));
                if (slot >= 0)
                    target.DelBuff(slot);
            }
            Projectile.NewProjectile(target.GetSource_FromThis(), target.Center, Vector2.Zero,
                ModContent.ProjectileType<TriadResonanceBolt>(), 0, 0, Main.myPlayer, TriadResonanceBolt.Shatter);
            float scale = Math.Clamp(owner.GetTotalDamage(damageClass).ApplyTo(1f), 1f, 1.25f);
            target.PlayerInteraction(owner.whoAmI);
            target.SimpleStrikeNPC((int)(1450 * scale), 0, damageType: damageClass, noPlayerInteraction: true);
            target.netUpdate = true;
        }
        finally
        {
            state.inBreak = false;
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || Main.GameUpdateCount % 6 != 0)
            return;
        NPC body = Body(npc);
        for (int i = 0; i < 3; i++)
            if (body.HasBuff(Mark(i)))
                Dust.NewDustPerfect(npc.Center + new Vector2((i - 1) * 14, -npc.height * .4f),
                    DustID.TintableDustLighted, -Vector2.UnitY, 30, WyrmArt.Soul(i), 1.35f).noGravity = true;
    }
}
