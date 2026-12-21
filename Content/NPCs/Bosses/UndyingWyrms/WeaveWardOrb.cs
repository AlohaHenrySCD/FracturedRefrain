using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;

public sealed class WeaveWardOrb : ModNPC
{
    internal static void Launch(UndyingWyrmBase weave, UndyingWyrmBase a, UndyingWyrmBase b)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC target = a.NPC.life / (float)a.NPC.lifeMax <= b.NPC.life / (float)b.NPC.lifeMax ? a.NPC : b.NPC;
        Vector2 at = weave.NPC.Center;
        int id = NPC.NewNPC(weave.NPC.GetSource_FromAI(), (int)at.X, (int)at.Y, ModContent.NPCType<WeaveWardOrb>(),
            ai0: weave.NPC.whoAmI, ai1: target.whoAmI, ai2: weave.BattleId);
        if (id < Main.maxNPCs)
            Main.npc[id].netUpdate = true;
    }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 38;
        NPC.damage = 0;
        NPC.lifeMax = 850;
        NPC.knockBackResist = 0;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = true;
        NPC.aiStyle = -1;
        NPC.DeathSound = SoundID.Shatter;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server)
        {
            NPC.rotation += .09f;
            Lighting.AddLight(NPC.Center, .55f, .18f, .8f);
        }
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC from = Main.npc[(int)NPC.ai[0]], to = Main.npc[(int)NPC.ai[1]];
        if (!from.active || !to.active || from.ModNPC is not WeaveWyrm w || w.BattleId != NPC.ai[2] ||
            to.ModNPC is not UndyingWyrmBase d || d.BattleId != w.BattleId || to.dontTakeDamage)
        {
            UndyingWyrmsWorldSystem.Remove(NPC);
            return;
        }
        if (++NPC.ai[3] >= 100)
        {
            d.RefreshWard();
            UndyingWyrmsWorldSystem.Remove(NPC);
            return;
        }
        NPC.velocity = Vector2.Lerp(from.Center, to.Center, NPC.ai[3] / 100) - NPC.Center;
        NPC.netUpdate |= NPC.ai[3] % 6 == 0;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (NPC.life <= 0 && Main.netMode != NetmodeID.Server)
            WyrmArt.Burst(NPC.Center, WyrmArt.Soul(2));
    }
}
