using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed class StarKnot : ModNPC
{
    private CrimsonSeamTailor Owner => (uint)NPC.ai[0] < Main.maxNPCs &&
        Main.npc[(int)NPC.ai[0]] is { active: true, ModNPC: CrimsonSeamTailor boss } &&
        boss.Encounter == NPC.ai[1] && boss.Phase == Act.Stitch ? boss : null;

    public override void SetStaticDefaults()
    {
        // Zero contact damage otherwise skips both difficulty scaling and the player balance hook.
        NPCID.Sets.NeedsExpertScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 112;
        NPC.lifeMax = TailorRules.KnotLife;
        NPC.knockBackResist = 0;
        NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.lavaImmune = true;
        NPC.dontCountMe = true;
        NPC.aiStyle = -1;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)(NPC.lifeMax * balance);

    public override bool CheckActive() => false;

    public override void AI()
    {
        if (Owner is { } boss)
            NPC.Center = boss.Focus;
        else if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            NPC.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
        }
    }

    public override void OnKill() => Owner?.BreakKnot();

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode != NetmodeID.Server && NPC.life > 0 && Owner is { Open: false })
            TailorView.DrawKnot(spriteBatch, NPC.Center - screenPos);
        return false;
    }
}
