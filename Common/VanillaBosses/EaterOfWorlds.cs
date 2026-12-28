using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class EaterRework : VanillaBossController
{
    internal static bool IsSegment(int type) =>
        type is NPCID.EaterofWorldsHead or NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail;

    protected override bool Matches(int type) => IsSegment(type);
    protected override int BaseLife => BossRules.SegmentLife;

    protected override void Tick(NPC npc, Player target)
    {
        // Eater segments have independent health. Vanilla reinitializes a split head.
        if (npc.type != NPCID.EaterofWorldsHead)
            return;
        if (Timer > 0)
            Timer--;
        bool buried = Collision.SolidCollision(npc.position, npc.width, npc.height);
        if (!buried && Step == 1 && Timer == 0 && npc.velocity.Y < 0)
        {
            Timer = 150;
            // Split heads surfacing together share one warning.
            foreach (Projectile other in Main.ActiveProjectiles)
                if (other.ModProjectile is CorruptSpit && other.ai[1] <= 30)
                {
                    Step = 0;
                    return;
                }
            for (int i = -1; i <= 1; i++)
                Fire<CorruptSpit>(npc, npc.Center, new Vector2(3.8f * i, -5.4f));
        }
        Step = (byte)(buried ? 1 : 0);
    }
}

// Player-owned hits are calculated on the attacking peer in tML. This is a
// per-projectile hit modifier, never a second NPC strike or a server AI timer.
public sealed class EaterPiercing : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private PierceHistory history;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        lateInstantiation && VanillaBossSystem.IsEnabled && entity.friendly;

    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        if (projectile.penetrate != -1 || !EaterRework.IsSegment(target.type) ||
            !target.TryGetGlobalNPC(out EaterRework segment))
            return;
        // Entity instances, not slots or realLife, distinguish split/reused segments.
        history ??= new PierceHistory();
        modifiers.FinalDamage *= history.Record(segment, Main.GameUpdateCount);
    }
}

public sealed class CorruptSpit : BossShot
{
    protected override int SourceType => NPCID.EaterofWorldsHead;
    protected override int MasterDamage => BossRules.Spit;
    protected override Color Tint => Color.MediumPurple;
    protected override int Preview => 64;
    protected override int Duration => 85;
    protected override Vector2 FlightAt(float tick) => Origin + Aim * tick + Vector2.UnitY * (.085f * tick * tick);
}
