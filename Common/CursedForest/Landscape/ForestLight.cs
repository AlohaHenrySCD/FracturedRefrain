using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

[Autoload(Side = ModSide.Client)]
public sealed class ForestLight : ModSystem
{
    // A client can leave the server during battle, before the restoration packet.
    public override void OnWorldUnload() => Main.tileRope[ModContent.TileType<ForestVine>()] = true;

    public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
    {
        if (!ForestWorld.Active)
            return;
        if (ForestWorld.Fighting)
        {
            (tileColor, backgroundColor) = (new Color(105, 89, 130), new Color(48, 36, 74));
            int boss = NPC.FindFirstNPC(ModContent.NPCType<HangingMan>());
            if (boss >= 0 && Main.npc[boss].ModNPC is HangingMan man && man.Daybreak > 0)
            {
                tileColor = Color.Lerp(tileColor, new Color(249, 211, 157), man.Daybreak);
                backgroundColor = Color.Lerp(backgroundColor, new Color(227, 164, 114), man.Daybreak);
            }
        }
        else if (ForestWorld.Cursed)
            (tileColor, backgroundColor) = (new Color(189, 152, 178), new Color(109, 79, 132));
        else
            (tileColor, backgroundColor) = (new Color(242, 204, 162), new Color(227, 164, 114));

        if (ForestWorld.Fighting)
            return;

        // The river reflects a cold sky. Above the high ropes the leaves catch
        // the sun even before the party has reached the spring.
        Vector2 at = Main.LocalPlayer.Center / 16f;
        float river = Utils.GetLerpValue(990, 1130, at.X, true) * Utils.GetLerpValue(1360, 1230, at.X, true);
        float treetop = Utils.GetLerpValue(388, 296, at.Y, true);
        if (ForestWorld.Cursed)
        {
            tileColor = Color.Lerp(tileColor, new Color(137, 178, 213), river);
            backgroundColor = Color.Lerp(backgroundColor, new Color(60, 108, 166), river);
            tileColor = Color.Lerp(tileColor, new Color(232, 185, 188), treetop);
            backgroundColor = Color.Lerp(backgroundColor, new Color(168, 127, 192), treetop);
        }
        else if (ForestWorld.Rescued)
        {
            // After the rescue the two lodges stop answering the shore fires.
            float dusk = Utils.GetLerpValue(West, Village + 65, at.X, true);
            tileColor = Color.Lerp(tileColor, new Color(119, 132, 179), dusk);
            backgroundColor = Color.Lerp(backgroundColor, new Color(73, 77, 124), dusk);
        }
    }
}

public sealed class ForestWaterScene : ModSceneEffect
{
    public override SceneEffectPriority Priority => SceneEffectPriority.BiomeHigh;

    public override bool IsSceneEffectActive(Player player) => ForestWorld.Active;

    public override ModWaterStyle WaterStyle => Main.dedServ ? null :
        ForestWorld.Resolved || Main.LocalPlayer.Center.X > (TunnelRight + 22) * 16 ||
        Main.LocalPlayer.Center.Y < (Floor + Canopy) * 8
            ? ModContent.GetInstance<ForestSpring>()
            : ModContent.GetInstance<ForestWater>();
}
