using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

// One home per pool, ridge or high branch. Only the authority tracks vacant homes.
public sealed class ForestHabitats : ModSystem
{
    internal readonly Dictionary<int, ulong> VacantUntil = new();
    public override void ClearWorld() => VacantUntil.Clear();
}

public abstract class ForestFoe : ModNPC
{
    internal const string Art = "FracturedRefrain/Common/CursedForest/Story/Foes/";
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestFoes.NPCs";
    protected static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    protected static readonly Color Sap = new(255, 97, 126);
    protected virtual bool Cursed => true;
    protected virtual bool Striking => false;
    protected virtual bool Exhausted => false;
    protected abstract int Frames { get; }
    protected abstract int Pose { get; }
    protected int Tick => (int)NPC.frameCounter;

    // ai[0..1] hold the original tile anchor, even after a charge. ai[2..3]
    // carry the action clock and the direction locked at the start of the tell.
    protected Vector2 Home => Feet((int)NPC.ai[0], (int)NPC.ai[1]);
    protected int Age => (int)NPC.ai[2];
    protected float Aim => NPC.ai[3];
    private static Dictionary<int, ulong> VacantUntil => ModContent.GetInstance<ForestHabitats>().VacantUntil;

    internal static bool Exposed(Vector2 center)
    {
        Point p = center.ToTileCoordinates();
        if (p.X <= West + 18 || p.X >= TunnelLeft - 20 || Math.Abs(p.X - Hollow) <= 34)
            return false;
        if (p.Y < Canopy + 40)
            return p.Y > Canopy - 30 && p.X < Altar - 30;
        return p.Y >= Floor - 40 && p.Y < PoolBottom && (p.X < Root - 29 || p.X > Mask + 31);
    }

    internal static void Populate()
    {
        if (!Authority || !ForestStory.Exploring)
            return;

        // Leave the approach on the right bank quiet. Both layers use the same homes.
        bool cursed = ForestWorld.Cursed;
        int pool = cursed ? ModContent.NPCType<ForestShade>() : ModContent.NPCType<Lilyback>();
        int ridge = cursed ? ModContent.NPCType<BriarTusker>() : ModContent.NPCType<AmberMoth>();
        int branch = cursed ? ModContent.NPCType<PendulumWeaver>() : ModContent.NPCType<AmberMoth>();

        // The ferry and the stag each own their clearing until the party passes.
        if (!cursed)
            Place(pool, 1122, WaterLine - 5);
        if (!ForestJourney.Reached(ForestBeat.Stag))
            return;
        foreach (int x in (ReadOnlySpan<int>)[493, 690, 935])
            Place(pool, x, WaterLine - (cursed ? 3 : 5));
        Place(ridge, 650, Floor - (cursed ? 6 : 10));
        if (!cursed || !ForestJourney.Reached(ForestBeat.StagSaved))
            Place(ridge, 985, cursed ? ForestStag.Road : Floor - 10);
        Place(branch, 642, Canopy - (cursed ? 14 : 7));
        Place(branch, 745, Canopy - (cursed ? 15 : 8));
        if (!cursed)
        {
            // The dry return normally bypasses all three hostile habitats.
            Place(ModContent.NPCType<AmberMoth>(), Altar - 20, Canopy - 5);
            Place(ModContent.NPCType<AmberMoth>(), Altar + 19, Floor - 6);
        }
    }

    private static void Place(int type, int x, int y)
    {
        if (x is 650 or 690 && ForestGarden.Playing)
            return;
        if (ForestWorld.Cursed && VacantUntil.TryGetValue(x, out ulong until) && Main.GameUpdateCount < until)
            return;
        Vector2 point = Feet(x, y);
        Player near = Nearest(point, 98 * 16);
        if (near == null || ForestWorld.Cursed && near.WithinRange(point, 18 * 16))
            return;
        foreach (NPC other in Main.ActiveNPCs)
            if (other.ModNPC is ForestFoe && other.ai[0] == x)
                return;

        int slot = NPC.NewNPC(new EntitySource_Misc("ForestHabitat"), (int)point.X, (int)point.Y, type,
            ai0: x, ai1: y, Target: near.whoAmI);
        if (slot < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: slot);
    }

    private static Player Nearest(Vector2 center, float radius, bool exposedOnly = false)
    {
        Player best = null;
        float limit = radius * radius;
        foreach (Player player in Main.ActivePlayers)
        {
            float d = Vector2.DistanceSquared(center, player.Center);
            if (d >= limit || !ForestWorld.Online(player) || exposedOnly && !Exposed(player.Center))
                continue;
            best = player;
            limit = d;
        }
        return best;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = Frames;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.NoMultiplayerSmoothingByType[Type] = Cursed;
        NPCID.Sets.CountsAsCritter[Type] = !Cursed;
    }

    protected void Configure(int width, int height, int drawOffset, int life = 5, int damage = 0)
    {
        NPC.aiStyle = -1;
        NPC.width = width;
        NPC.height = height;
        DrawOffsetY = drawOffset;
        NPC.noGravity = NPC.noTileCollide = true;
        NPC.knockBackResist = 0;
        NPC.lifeMax = life;
        NPC.damage = damage;
        NPC.defense = Cursed ? 38 : 0;
        NPC.value = Cursed ? Item.buyPrice(silver: 4) : 0;
        NPC.friendly = NPC.dontTakeDamage = !Cursed;
        NPC.chaseable = Cursed;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath6;
    }

    public override bool CheckActive() => false;
    public override bool CanHitNPC(NPC target) => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        Striking && ForestStory.Exploring && ForestWorld.Cursed && Exposed(target.Center);

    public override void FindFrame(int frameHeight)
    {
        NPC.frameCounter++;
        NPC.frame.Y = Pose * frameHeight;
    }

    public override Color? GetAlpha(Color drawColor) => Color.Lerp(drawColor, Color.White, .23f);

    public override void AI()
    {
        if (!ForestStory.Exploring || ForestWorld.Cursed != Cursed ||
            NPC.ai[0] is 650 or 690 && ForestGarden.Playing || Authority && Nearest(Home, 126 * 16) == null)
        {
            ForestStory.Remove(NPC);
            return;
        }
        if (Age != 0)
            NPC.ai[2]++;
        Act();
        if (Exhausted && Main.netMode != NetmodeID.Server && Age % 4 == 0)
        {
            Vector2 spark = NPC.Top + new Vector2(MathF.Sin(Age * .23f) * 21, -14);
            Dust.NewDustPerfect(spark, DustID.TintableDustLighted, -Vector2.UnitY, 0,
                new Color(255, 215, 105), 1.45f).noGravity = true;
        }
    }

    protected abstract void Act();

    protected Player Watch(float radius)
    {
        if (!Authority)
            return null;
        Player target = Nearest(NPC.Center, radius, Cursed);
        if (target != null && NPC.target != target.whoAmI)
        {
            NPC.target = target.whoAmI;
            NPC.netUpdate = true;
        }
        return target;
    }

    protected void Begin(float direction)
    {
        NPC.ai[2] = 1;
        NPC.ai[3] = direction;
        NPC.netUpdate = true;
    }

    protected void Rest()
    {
        NPC.ai[2] = NPC.ai[3] = 0;
        if (Authority)
            NPC.netUpdate = true;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        if (Cursed)
            npcLoot.Add(ItemDropRule.Common(ModContent.ItemType<MapleDrop>(), 2));
    }

    // The whole body opens up. Minions and piercing projectiles benefit too.
    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Exhausted)
            modifiers.FinalDamage *= 1.3f;
    }

    public override void OnKill()
    {
        if (Authority && Cursed)
            VacantUntil[(int)NPC.ai[0]] = Main.GameUpdateCount + 60 * 75;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < (NPC.life <= 0 ? 18 : 2); i++)
            Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.TintableDustLighted,
                hit.HitDirection, -1, 50, Sap, 1.2f).noGravity = true;
    }
}
