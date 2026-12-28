using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class MachineWave : ArsenalShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Wardrobe/WardrobeBolt";
    public override void SetDefaults() => Setup(DamageClass.Melee, 52, 42);

    public override void AI()
    {
        if (Projectile.ai[0] == 0)
        {
            Face(DustID.Torch);
            return;
        }
        Projectile.DamageType = DamageClass.Ranged;
        Projectile.ArmorPenetration = 36;
        if (Projectile.ai[0] == 2)
        {
            Projectile.timeLeft = System.Math.Min(Projectile.timeLeft, 6);
            return;
        }
        Projectile.extraUpdates = 2;
        Face(DustID.Electric);
    }

    public override bool? CanHitNPC(NPC target) =>
        Projectile.ai[0] == 2 && target.whoAmI != (int)Projectile.ai[1] ? false : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || !MachineRules.Chain((int)Projectile.ai[0], Projectile.ai[1] != 0)) return;
        Projectile.ai[1] = 1;
        Projectile.netUpdate = true;
        NPC previous = target;
        for (int i = 0; i < 2; i++)
        {
            NPC next = null;
            float range = 340;
            foreach (NPC n in Main.ActiveNPCs)
            {
                if (n == target || n == previous || !n.CanBeChasedBy() || !n.WithinRange(previous.Center, range)) continue;
                next = n;
                range = n.Distance(previous.Center);
            }
            if (next == null) break;
            Spawn<MachineWave>(next.Center, Vector2.Zero, .5f, 2, next.whoAmI, previous.whoAmI);
            previous = next;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Projectile.ai[0] == 0) return DrawCentered(Color.Orange, fitWidth: true);
        if (Projectile.ai[0] == 2 && ((uint)(int)Projectile.ai[2] >= Main.maxNPCs ||
            !Main.npc[(int)Projectile.ai[2]].active)) return false;
        Vector2 start = Projectile.ai[0] == 2 ? Main.npc[(int)Projectile.ai[2]].Center :
            Projectile.Center - Projectile.velocity * 6;
        AttackCues.Current(start, Projectile.Center, Projectile.timeLeft);
        return DrawCentered(Color.Cyan);
    }
}
