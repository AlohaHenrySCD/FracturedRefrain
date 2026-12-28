using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class CultistRework : VanillaBossController
{
    private bool choosing;
    protected override bool Matches(int type) => type == NPCID.CultistBoss;
    protected override int BaseLife => BossRules.CultistLife;
    protected override int? BaseDefense => 42;

    public override bool PreAI(NPC npc)
    {
        choosing = npc.ai[0] == 0;
        if (Main.netMode == NetmodeID.MultiplayerClient || !VanillaBossSystem.IsEnabled ||
            !npc.HasValidTarget || !npc.HasPlayerTarget)
            return true;

        // Advance past only the vanilla emission frames. Keep the original
        // movement, spell selection, ritual, clone hits and punishment intact.
        int state = (int)npc.ai[0], tick = (int)npc.ai[1];
        int interval = Main.getGoodWorld ? 10 : Main.expertMode ? 12 : 18;
        if ((state == 2 && tick == 4) || (state == 3 && tick >= 4 && (tick - 4) % interval == 0) ||
            (state == 4 && tick == 20))
        {
            if (tick == 4 || state == 4)
                Cast(npc, Main.player[npc.target], state);
            npc.ai[1]++;
            npc.netUpdate = true;
        }
        return true;
    }

    protected override void Tick(NPC npc, Player target)
    {
        if (choosing && npc.ai[0] == 1)
            SpeedFormation(npc);
        if (npc.ai[0] == 0 && npc.ai[1] == 1 && BossRules.BelowHalf(npc.life, npc.lifeMax))
        {
            npc.ai[1] += 12;
            npc.netUpdate = true;
        }
    }

    // Vanilla moves once every two ticks. Resample each route at launch on
    // the authority so the real cultist and all clones keep their destinations.
    internal static void SpeedFormation(NPC boss)
    {
        int steps = (int)boss.ai[1] / 2;
        int faster = (int)System.Math.Round(steps / BossRules.MoveSpeed);
        if (faster < 1 || steps <= faster)
            return;
        foreach (NPC actor in Main.ActiveNPCs)
        {
            if (actor != boss && (actor.type != NPCID.CultistBossClone || actor.ai[3] != boss.whoAmI))
                continue;
            Vector2 original = actor.velocity;
            actor.velocity *= (float)steps / faster;
            actor.ai[1] = faster * 2;
            // Undo and reapply vanilla's launch offset for already processed slots.
            if (actor.whoAmI <= boss.whoAmI)
                actor.position += original - actor.velocity;
            actor.netUpdate = true;
        }
    }

    private void Cast(NPC npc, Player player, int state)
    {
        Vector2 focus = player.Center + player.velocity * 15;
        if (BossRules.BelowHalf(npc.life, npc.lifeMax) && ++Step == 3)
        {
            Step = 0;
            for (int i = -1; i <= 1; i += 2)
                Fire<StarCross>(npc, focus, new Vector2(i * 700, 480), i);
            return;
        }
        switch (state)
        {
            case 2:
                Vector2 crystal = npc.Center - Vector2.UnitY * 60;
                Vector2 aim = (focus - crystal).SafeNormalize(Vector2.UnitY) * 10;
                for (int i = 0; i < 6; i++)
                    Fire<FrostSplit>(npc, crystal, aim.RotatedBy(i * MathHelper.Pi / 3 - .36f));
                break;
            case 3:
                for (int i = 0; i < 3; i++)
                    Fire<HuntingFlame>(npc, npc.Center, npc.DirectionTo(focus) * 6, i);
                break;
            case 4:
                Vector2 orb = npc.Center - Vector2.UnitY * 100;
                for (int i = -1; i <= 1; i += 2)
                {
                    Vector2 origin = orb + Vector2.UnitX * (i * 118);
                    Fire<CrossArc>(npc, origin, (focus - origin).SafeNormalize(Vector2.UnitY) * 1850);
                }
                break;
        }
    }
}

public sealed class FrostSplit : HardmodeShot
{
    protected override int SourceType => NPCID.CultistBoss;
    protected override int MasterDamage => BossRules.Frost;
    protected override Color Tint => Color.LightSkyBlue;
    protected override int Preview => 50;
    protected override Vector2 FlightAt(float tick) => Origin + Aim.RotatedBy(.009f * tick) * tick;
}

public sealed class HuntingFlame : HardmodeShot
{
    protected override int SourceType => NPCID.CultistBoss;
    protected override int MasterDamage => BossRules.Fireball;
    protected override Color Tint => Color.OrangeRed;
    protected override int Warning => 30 + (int)Projectile.ai[2] * 8;
    protected override int Duration => 80;
    protected override int Size => 20;
    protected override int Preview => 40;
    protected override void OnLaunch()
    {
        if (Source.HasValidTarget && Source.HasPlayerTarget)
        {
            Player p = Main.player[Source.target];
            Vector2 pursuit = (p.Center + p.velocity * 12 - Origin).SafeNormalize(Vector2.UnitY);
            Projectile.velocity = Aim.RotatedBy(Aim.ToRotation().AngleTowards(pursuit.ToRotation(), .22f) - Aim.ToRotation());
        }
    }
    protected override Vector2 FlightAt(float tick) =>
        Origin + Aim.RotatedBy((Projectile.ai[2] - 1) * (.4f - .009f * tick)) * (tick + .017f * tick * tick);
}

public sealed class CrossArc : WarningBeam
{
    protected override int SourceType => NPCID.CultistBoss;
    protected override int MasterDamage => BossRules.Arc;
    protected override Color Tint => Color.DeepSkyBlue;
    protected override int Warning => 36;
    protected override void Draw()
    {
        base.Draw();
        if (!Live)
            Ring(Origin, 20, 5, Color.White);
    }
}

public sealed class StarCross : WarningBeam
{
    protected override int SourceType => NPCID.CultistBoss;
    protected override int MasterDamage => BossRules.Star;
    protected override Color Tint => Color.Orchid;
    protected override int Warning => 36;
    protected override Vector2 Start => Origin - Aim;
    protected override Vector2 Ray => Aim * 2;
    protected override void Draw()
    {
        base.Draw();
        if (Live)
            return;
        Vector2 star = Origin + Aim.RotatedBy((Age - Warning) * .04f * Projectile.ai[2]) * .35f;
        Ring(star, 12, 5, Color.Gold);
        Line(star - Vector2.UnitY * 24, star + Vector2.UnitY * 24, 3, Color.White);
    }
}
