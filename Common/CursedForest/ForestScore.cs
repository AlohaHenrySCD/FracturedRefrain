using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestScore : ModSceneEffect
{
    private bool above;
    private static int Track(int index, int fallback) =>
        ForestMusicBox.MusicFor(index) is > 0 and var slot ? slot : fallback;

    internal static int Battle => Track(3, MusicID.Boss4);

    public override bool IsSceneEffectActive(Player player)
    {
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return false;
        if (!ForestWorld.Active)
            return above = false;
        // The lift and the fall back to the roots cross the same treetops.
        // Keep the cue through short drops without repeatedly restarting it.
        above = player.Center.Y < (above ? 402 : 370) * 16;
        return true;
    }

    // The server may send the ending a frame before it removes the boss NPC.
    public override SceneEffectPriority Priority => ForestWorld.Fighting ||
        ForestWorld.Slain && NPC.AnyNPCs(ModContent.NPCType<HangingMan>())
        ? SceneEffectPriority.BossHigh : SceneEffectPriority.Event;

    public override int Music
    {
        get
        {
            if (Main.dedServ || !ForestWorld.Active)
                return -1;
            if (ForestWorld.Fighting)
            {
                // Scene music follows the actor even outside the NPC music radius.
                // Zero is tML's silence slot. Leave the impact and the hand audible.
                int index = NPC.FindFirstNPC(ModContent.NPCType<HangingMan>());
                if (index >= 0 && Main.npc[index].ModNPC is HangingMan actor)
                {
                    if (actor.Quiet)
                        return 0;
                    if (actor.Reclaimed)
                        return Track(4, Battle);
                }
                return Battle;
            }

            if (ForestVigil.Finished && ForestPlayhouse.Playing >= 0)
                return Track(ForestPlayhouse.Playing, MusicID.TownDay);
            if (ForestWorld.Slain && above && !ForestJourney.Reached(ForestBeat.Crown))
                return Track(1, MusicID.Space);
            if (ForestWorld.Resolved || ForestJourney.Reached(ForestBeat.Crown) && !ForestWorld.Cursed)
                return Track(5, MusicID.TownDay);
            if (ForestStag.Engaged && Main.LocalPlayer.Center.X / 16f is >= 895 and < 1010)
                return Track(2, MusicID.Boss1);
            return above ? Track(1, MusicID.Space) : Track(0, MusicID.Jungle);
        }
    }
}
