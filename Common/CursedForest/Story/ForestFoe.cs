using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public abstract class ForestFoe : ModNPC
{
    protected abstract int Sprite { get; }
    public override string LocalizationCategory => "ForestStory.NPCs";
    public override string Texture => $"Terraria/Images/NPC_{Sprite}";

    // Keep the tunnel exit, tree climb, conversation and bath safe for either player.
    private static bool Exposed(Vector2 point)
    {
        Point tile = point.ToTileCoordinates();
        return tile.X > West + 8 && tile.X < TunnelLeft - 8 && tile.Y >= Canopy - 38 && tile.Y < Floor &&
            Math.Abs(tile.X - Hollow) > 10 &&
            (tile.Y < Floor - 25 || tile.X < Root - 20 || tile.X > Mask + 17) &&
            (Math.Abs(tile.Y - Canopy) > 14 || Math.Abs(tile.X - Altar) > 20);
    }

    internal static void Populate()
    {
        int type = ForestWorld.Cursed ? ModContent.NPCType<ForestShade>() : ModContent.NPCType<AmberMoth>();
        foreach (Player player in Main.ActivePlayers)
        {
            if (!ForestWorld.Online(player) || !Exposed(player.Center))
                continue;

            int nearby = 0;
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.type == type && npc.WithinRange(player.Center, 1400))
                    nearby++;
            if (nearby >= 2)
                continue;

            int side = Main.rand.NextBool() ? 1 : -1;
            for (int i = 0; i < 6; i++, side *= -1)
            {
                Vector2 pos = player.Center + new Vector2(side * Main.rand.Next(760, 1080), -Main.rand.Next(64, 210));
                if (!Exposed(pos) || Collision.SolidCollision(pos - new Vector2(24, 40), 48, 40))
                    continue;
                int closest = Player.FindClosest(pos, 0, 0);
                if (Main.player[closest].WithinRange(pos, 640))
                    continue;

                int slot = NPC.NewNPC(player.GetSource_Misc("ForestPatrol"), (int)pos.X, (int)pos.Y, type, Target: player.whoAmI);
                if (slot < Main.maxNPCs && Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, number: slot);
                break;
            }
        }
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Main.npcFrameCount[Sprite];
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.width = NPC.height = 38;
        NPC.noGravity = NPC.noTileCollide = true;
        NPC.lifeMax = 1200;
        NPC.damage = 48;
        NPC.defense = 34;
        NPC.knockBackResist = .4f;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Exposed(target.Center);

    public override void FindFrame(int frameHeight)
    {
        if (++NPC.frameCounter >= 6)
        {
            NPC.frameCounter = 0;
            NPC.frame.Y = (NPC.frame.Y + frameHeight) % (Main.npcFrameCount[Type] * frameHeight);
        }
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            NPC.TargetClosest();
            if (!ForestStory.Exploring || ForestWorld.Resolved || ForestWorld.Cursed != (this is ForestShade) ||
                !NPC.HasValidTarget || !Exposed(Main.player[NPC.target].Center) || !NPC.WithinRange(Main.player[NPC.target].Center, 1700))
            {
                ForestStory.Remove(NPC);
                return;
            }
        }
        if (!NPC.HasValidTarget)
            return;

        NPC.spriteDirection = NPC.direction;
        NPC.rotation = NPC.velocity.X * .04f;
        NPC.ai[0]++;
        Move(Main.player[NPC.target].Center);
    }

    protected abstract void Move(Vector2 target);
}

public sealed class ForestShade : ForestFoe
{
    protected override int Sprite => NPCID.Wraith;
    public override Color? GetAlpha(Color drawColor) => new Color(194, 140, 255, 160);

    protected override void Move(Vector2 target)
    {
        Vector2 drift = new(0, MathF.Sin(NPC.ai[0] * .05f) * 48);
        NPC.velocity = Vector2.Lerp(NPC.velocity, (target + drift - NPC.Center).SafeNormalize(Vector2.Zero) * 6.4f, .07f);
    }
}

public sealed class AmberMoth : ForestFoe
{
    protected override int Sprite => NPCID.Moth;
    public override Color? GetAlpha(Color drawColor) => Color.Lerp(drawColor, Color.Orange, .5f);

    protected override void Move(Vector2 target)
    {
        int phase = (int)NPC.ai[0] % 144;
        if (phase < 94)
        {
            Vector2 perch = target + new Vector2(-NPC.direction * 120, -130);
            NPC.velocity = Vector2.Lerp(NPC.velocity, (perch - NPC.Center).SafeNormalize(Vector2.Zero) * 7f, .08f);
        }
        else if (phase < 114)
        {
            NPC.velocity *= .88f;
            if (Main.netMode != NetmodeID.Server)
                Lighting.AddLight(NPC.Center, .95f, .52f, .06f);
        }
        else if (phase == 114 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            NPC.velocity = (target - NPC.Center).SafeNormalize(Vector2.UnitY) * 10f;
            NPC.netUpdate = true;
        }
    }
}
