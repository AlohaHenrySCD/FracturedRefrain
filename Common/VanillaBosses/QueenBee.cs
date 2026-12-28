using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class QueenBeeRework : VanillaBossController
{
    protected override bool Matches(int type) => type == NPCID.QueenBee;
    protected override int BaseLife => BossRules.BeeLife;
    protected override int? BaseDefense => 10;

    protected override void Tick(NPC npc, Player target)
    {
        // Odd sub-states are dashes. ai[2] switches to 1 for braking.
        if (npc.ai[0] != 0 || (int)npc.ai[1] % 2 != 1 || npc.ai[2] != 0)
        {
            Timer = 0;
            return;
        }
        if (BossRules.DropBubble(++Timer))
        {
            Fire<HoneyBubble>(npc, npc.Center, Vector2.Zero);
            npc.netUpdate = true;
        }
    }

    internal void EchoStinger(NPC npc, Projectile sting)
    {
        Step ^= 1;
        npc.netUpdate = true;
        Fire<StaggeredStinger>(npc, sting.Center, sting.velocity.RotatedBy(Step == 0 ? -.14 : .14));
    }
}

public sealed class QueenBeeVolley : GlobalProjectile
{
    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) =>
        entity.type == ProjectileID.QueenBeeStinger && VanillaBossSystem.IsEnabled;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (NativeBossProjectiles.NativeParent(projectile, source) is not NPC { type: NPCID.QueenBee, active: true } bee)
            return;
        // The echo gets its own launch multiplier, so give it the unmodified velocity.
        if (BossRules.BelowHalf(bee.life, bee.lifeMax) && bee.TryGetGlobalNPC(out QueenBeeRework controller))
            controller.EchoStinger(bee, projectile);
        projectile.velocity *= BossPace.Speed;
    }
}

public sealed class HoneyBubble : BossShot
{
    protected override int SourceType => NPCID.QueenBee;
    protected override int MasterDamage => BossRules.Bubble;
    protected override Color Tint => Color.Gold;
    protected override int Size => 104;
    protected override int Duration => 8;
    protected override int Warning => 45;

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        target.AddBuff(BuffID.Poisoned, 120);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.DistanceSquared(Origin, targetHitbox.ClosestPointInRect(Origin)) <= Size * Size / 4;

    protected override void Draw()
    {
        Color flash = Live || Age % 10 < 5 ? Color.White : Tint;
        Ring(Origin, Size / 2, Live ? 9 : 2, Tint);
        Ring(Origin, Live ? 26 : 10 + Age * .7f, Live ? 48 : 5, flash);
    }
}

public sealed class StaggeredStinger : BossShot
{
    protected override int SourceType => NPCID.QueenBee;
    protected override int MasterDamage => BossRules.Sting;
    protected override Color Tint => Color.YellowGreen;
    protected override int Warning => 42;
    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        target.AddBuff(BuffID.Poisoned, 120);
}
