using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class NativeBossMovement : GlobalNPC
{
    // Attached limbs, worm bodies and fixed objectives follow their original positioning.
    // The cultist's timed formation has its own movement rule.
    private static bool Moves(int type) => type is
        NPCID.KingSlime or NPCID.EyeofCthulhu or NPCID.EaterofWorldsHead or NPCID.BrainofCthulhu or
        NPCID.QueenBee or NPCID.Deerclops or NPCID.SkeletronHead or NPCID.SkeletronHand or NPCID.WallofFlesh or
        NPCID.QueenSlimeBoss or NPCID.TheDestroyer or NPCID.Probe or NPCID.Retinazer or NPCID.Spazmatism or
        NPCID.SkeletronPrime or NPCID.PrimeSaw or NPCID.PrimeVice or NPCID.PrimeLaser or NPCID.PrimeCannon or
        NPCID.Plantera or NPCID.PlanterasTentacle or NPCID.Golem or NPCID.GolemHeadFree or
        NPCID.GolemFistLeft or NPCID.GolemFistRight or NPCID.DukeFishron or NPCID.HallowBoss or
        NPCID.CultistDragonHead or NPCID.MoonLordCore or NPCID.MoonLordHand or NPCID.MoonLordFreeEye or
        NPCID.DD2Betsy or NPCID.MartianSaucerCore or NPCID.PirateShip or NPCID.Pumpking or
        NPCID.PumpkingBlade or NPCID.MourningWood or NPCID.Everscream or NPCID.SantaNK1 or
        NPCID.IceQueen or NPCID.DD2DarkMageT1 or NPCID.DD2DarkMageT3 or NPCID.DD2OgreT2 or NPCID.DD2OgreT3;

    internal static bool Fires(int type) => Moves(type) || type is
        NPCID.EaterofWorldsBody or NPCID.EaterofWorldsTail or NPCID.WallofFleshEye or
        NPCID.TheDestroyerBody or NPCID.TheDestroyerTail or NPCID.GolemHead or NPCID.MoonLordHead or
        NPCID.SlimeSpiked or NPCID.QueenSlimeMinionBlue or NPCID.QueenSlimeMinionPink or NPCID.QueenSlimeMinionPurple or
        NPCID.CultistBoss or NPCID.CultistBossClone or NPCID.AncientDoom or
        NPCID.MartianSaucer or NPCID.MartianSaucerTurret or NPCID.MartianSaucerCannon or NPCID.PirateShipCannon or
        NPCID.LunarTowerSolar or NPCID.LunarTowerVortex or NPCID.LunarTowerNebula or NPCID.LunarTowerStardust;

    public override bool AppliesToEntity(NPC npc, bool lateInstantiation) =>
        Moves(npc.type) && VanillaBossSystem.IsEnabled;

    // AI is skipped when RushMovement or a probe lock owns the tick. Both peers
    // take the same extra step, leaving the velocity used by AI and SyncNPC intact.
    public override void AI(NPC npc)
    {
        if (!npc.active || npc.life <= 0 || npc.friendly || npc.velocity == Vector2.Zero ||
            npc.velocity.LengthSquared() > 64 * 64 ||
            (npc.type == NPCID.MoonLordCore && npc.ai[0] is not (0 or 1)) ||
            (npc.type == NPCID.WallofFlesh && npc.localAI[1] != 0) ||
            (NPC.IsMechQueenUp && npc.type is NPCID.Retinazer or NPCID.Spazmatism or NPCID.TheDestroyer))
            return;

        Vector2 extra = npc.velocity * (BossRules.MoveSpeed - 1f);
        // Deerclops handles gravity in its AI despite noGravity and noTileCollide.
        if (!npc.noGravity || !npc.noTileCollide || npc.type is NPCID.WallofFlesh or NPCID.Deerclops)
            extra.Y = 0;
        if (npc.type == NPCID.MoonLordHand)
        {
            // Vanilla clamps each hand's next center relative to the core.
            int slot = (int)npc.ai[3];
            if ((uint)slot >= Main.maxNPCs || Main.npc[slot] is not { active: true, type: NPCID.MoonLordCore } core)
                return;
            Vector2 reach = npc.Center + npc.velocity + extra - core.Center;
            if (System.Math.Abs(reach.X) is < 330 or > 700 || reach.Y is < -210 or > -60)
                return;
        }
        Vector2 end = npc.position + npc.velocity + extra;
        if (end.X < 16 || end.Y < 16 || end.X + npc.width > (Main.maxTilesX - 1) * 16 ||
            end.Y + npc.height > (Main.maxTilesY - 1) * 16)
            return;
        if (!npc.noTileCollide)
        {
            npc.GetTileCollisionParameters(out Vector2 position, out int width, out int height);
            extra = Collision.TileCollision(position, extra, width, height);
        }
        npc.position += extra;
    }
}
