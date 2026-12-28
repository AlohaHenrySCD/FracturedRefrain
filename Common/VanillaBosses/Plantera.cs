using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class PlanteraRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.Plantera;
    protected override int BaseLife => BossRules.PlanteraLife;
    protected override void Tick(NPC npc, Player target)
    {
        if (!BossRules.BelowHalf(npc.life, npc.lifeMax))
        {
            if (++Timer is 45 or 59 or 73)
                Fire<PetalShot>(npc, npc.Center, npc.DirectionTo(target.Center) * 13);
            if (Timer == 150)
            {
                Vector2 aim = npc.DirectionTo(target.Center) * 10;
                for (int i = -2; i <= 2; i++)
                    Fire<ThornBall>(npc, npc.Center, aim.RotatedBy(i * .22f));
            }
            if (Timer == 240)
                Timer = 0;
            return;
        }
        if (Step == 0)
        {
            Timer = 0;
            Step = 1;
        }
        if (++Timer == 35)
        {
            // Omit two opposite spokes. Reverse the spiral on the next bloom.
            Vector2 aim = npc.DirectionTo(target.Center) * 7;
            for (int i = 0; i < 16; i++)
                if (i % 8 != 0)
                    Fire<SpiralSpore>(npc, npc.Center, aim.RotatedBy(MathHelper.TwoPi * i / 16), Step == 1 ? 1 : -1);
        }
        if (Timer == 135)
            Fire<PlanteraBite>(npc, npc.Center, npc.DirectionTo(target.Center + target.velocity * 8) * 18);
        if (Timer == 225)
        {
            Timer = 0;
            Step = (byte)(3 - Step);
        }
    }
}

public sealed class PlanteraGrip : GlobalNPC
{
    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        npc.type == NPCID.PlanterasHook && VanillaBossSystem.IsEnabled;
    public override bool PreAI(NPC npc)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && (uint)NPC.plantBoss < Main.maxNPCs &&
            Main.npc[NPC.plantBoss] is { active: true, type: NPCID.Plantera } plant &&
            BossRules.BelowHalf(plant.life, plant.lifeMax))
            npc.localAI[0]--; // shorten vanilla re-grip without moving multiple hooks at once
        return true;
    }
}

public sealed class PlanteraBite : RushPath
{
    protected override int SourceType => NPCID.Plantera;
}

public sealed class PetalShot : HardmodeShot
{
    protected override int SourceType => NPCID.Plantera;
    protected override int MasterDamage => BossRules.Petal;
    protected override Color Tint => Color.HotPink;
}

public sealed class ThornBall : HardmodeShot
{
    protected override int SourceType => NPCID.Plantera;
    protected override int MasterDamage => BossRules.Thorn;
    protected override int Warning => 36;
    protected override int Size => 24;
    protected override int Preview => 48;
    protected override Color Tint => Color.YellowGreen;
    protected override Vector2 FlightAt(float tick) => base.FlightAt(tick) + Vector2.UnitY * (.036f * tick * tick);
}

public sealed class SpiralSpore : HardmodeShot
{
    protected override int SourceType => NPCID.Plantera;
    protected override int MasterDamage => BossRules.Spore;
    protected override Color Tint => Color.SpringGreen;
    protected override Vector2 FlightAt(float tick) => Origin + Aim.RotatedBy(.009f * tick * Projectile.ai[2]) * tick;
}
