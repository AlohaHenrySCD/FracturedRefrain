using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// The two seed pods sit at the actual 20% and 60% life gates. Leave drawing
// the health, numbers and placement to tML and respect its boss bar settings.
public sealed class BranchboundBar : ModBossBar
{
    public override string Texture => HangingMan.Art + Name;

    public override Asset<Texture2D> GetIconTexture(ref Rectangle? iconFrame) =>
        ModContent.Request<Texture2D>(HangingMan.Art + "HangingMan_Head_Boss");

    public override bool PreDraw(SpriteBatch spriteBatch, NPC npc, ref BossBarDrawParams drawParams) =>
        npc.ModNPC is HangingMan boss && boss.ShowBar;
}
