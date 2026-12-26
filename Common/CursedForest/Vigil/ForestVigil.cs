using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

// One shared drum circle. Each correct answer seats a passenger. When the boat
// sails the circle is optional scenery and the two landing bells stay lit.
public sealed partial class ForestVigil : ModNPC
{
    internal const string Art = "FracturedRefrain/Common/CursedForest/Vigil/";
    internal const int Landing = 493, Deck = Floor - 2, ShorePost = 1390, VillagePost = 361;
    private const int Call = 50, Beat = 33, Sailing = 5, Crossing = 660;
    private static ReadOnlySpan<int> Starts => [0, 0, 3, 7, 12, 17];
    private static ReadOnlySpan<int> Voices => [0, 1, 2, 2, 0, 2, 1, 0, 2, 1, 2, 0, 1, 0, 1, 1, 2];
    // 0 waits for the first player. 1-4 are calls, 5 is the last crossing.
    private int Verse => (int)NPC.ai[0];
    private int Age => (int)NPC.ai[1];
    private int Seats => (int)NPC.ai[2];
    private int Retries => (int)NPC.ai[3];
    private int Count => Starts[Verse + 1] - Starts[Verse];
    private int Reply => Call + Beat * Count;
    private bool Playing => Verse is > 0 and < Sailing;
    private bool Listening => Playing && Age >= Reply;
    internal bool SailingToVillage => Verse == Sailing && Age < Crossing + 140;
    private int lastTap = -1;
    private static int slot = -1;

    internal static bool Finished => ForestJourney.Reached(ForestBeat.Vigil);
    internal static ForestVigil Boat => (uint)slot < Main.maxNPCs &&
        Main.npc[slot] is { active: true, ModNPC: ForestVigil boat } ? boat : null;
    internal static string Line(string key) => Language.GetTextValue("Mods.FracturedRefrain.ForestVigil." + key);
    internal static Vector2 Stand(int hand) => Feet(Landing + 4 * (hand - 1), Deck);
    private static int Voice(int position) => ForestWorld.Rescued ? 2 - Voices[position] : Voices[position];

    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestVigil.NPCs";
    public override void SetStaticDefaults()
    {
        NPCID.Sets.NoMultiplayerSmoothingByType[Type] = NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = 288;
        NPC.height = 100;
        NPC.aiStyle = -1;
        NPC.lifeMax = 100;
        NPC.friendly = NPC.dontTakeDamage = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = true;
        NPC.chaseable = false;
        NPC.npcSlots = NPC.knockBackResist = 0;
    }

    public override bool CheckActive() => false;

    internal static void Act(Player player, byte action)
    {
        if (!ForestWorld.Resolved)
            return;
        if (action is 123 or 124)
        {
            if (!Finished)
                return;
            int from = action == 123 ? ShorePost : VillagePost;
            Tile post = Main.tile[from, Floor - 4];
            if (post.HasUnactuatedTile && post.TileType == ModContent.TileType<FerryBell>() &&
                player.WithinRange(Feet(from, Floor - 3), 160))
                ForestPlayer.MoveTo(player, action == 123 ? Feet(VillagePost, Floor) : Feet(ShorePost, Floor));
            return;
        }
        if (Finished || action is < 120 or > 122 || Boat is not { } conductor)
            return;
        int hand = action - 120;
        Point at = Stand(hand).ToTileCoordinates();
        Tile drum = Main.tile[at.X, Deck - 2];
        if (drum.HasUnactuatedTile && drum.TileType == ModContent.TileType<RiverDrum>() &&
            player.WithinRange(Stand(hand) - Vector2.UnitY * 32, 152))
            conductor.Tap(hand);
    }

    private void Tap(int hand)
    {
        if (Verse == 0)
            NPC.ai[0] = 1;
        else
        {
            // Two players hitting the same drum on the same beat count once.
            if (!Listening || Age - lastTap < 9)
                return;
            if (hand == Voice(Seats))
            {
                NPC.ai[2]++;
                if (Seats == Starts[Verse + 1])
                {
                    NPC.ai[0]++;
                    NPC.ai[3] = 0;
                }
                else
                {
                    lastTap = Age;
                    NPC.netUpdate = true;
                    return;
                }
            }
            else
            {
                NPC.ai[2] = Starts[Verse];
                NPC.ai[3]++;
            }
        }

        NPC.ai[1] = 0;
        lastTap = -1;
        NPC.netUpdate = true;
        if (Verse == Sailing)
            ForestJourney.Finish(ForestBeat.Vigil);
    }

    private static float Ease(float f) => MathHelper.SmoothStep(0, 1, Math.Clamp(f, 0, 1));

    public override void AI()
    {
        slot = NPC.whoAmI;
        if (!ForestStory.Exploring || !ForestWorld.Resolved || Finished && Verse != Sailing)
        {
            ForestStory.Remove(NPC);
            return;
        }
        NPC.timeLeft = 300;
        NPC.velocity = Vector2.Zero;
        ++NPC.ai[1];
        NPC.Center = Feet(Landing, Deck - 11);
        if (Verse == Sailing)
        {
            float t = Ease((Age - 85) / (float)Crossing);
            NPC.Center = Vector2.Lerp(Feet(Landing, 442), Feet(Village, 442), t) -
                Vector2.UnitY * (80 * (1 - Ease(Age / 75f)) + 310 * Ease((t - .76f) * 4.2f));
            if (Age >= Crossing + 270)
            {
                ForestStory.Remove(NPC);
                return;
            }
            if (Main.netMode == NetmodeID.Server && Age % 60 == 0)
                NPC.netUpdate = true;
        }
        if (Main.netMode != NetmodeID.Server)
            Perform();
    }
}
