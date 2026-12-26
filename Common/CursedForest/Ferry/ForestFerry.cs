using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

// The boat owns the puzzle. Its native NPC state is enough for a traveller who
// comes in halfway through a crossing to see the same sail, reflections and fish.
public sealed class ForestFerry : ModNPC
{
    internal const int GateX = 1034;
    internal const string Art = "FracturedRefrain/Common/CursedForest/Ferry/";
    private const string Key = "Mods.FracturedRefrain.ForestFerry.";
    private enum Crossing { Wake, Passenger, Stowaway, Leap, Current, Crest, Depart }
    private Crossing Part => (Crossing)(int)NPC.ai[0];
    private int Age => (int)NPC.ai[1];
    private int Variant => (int)NPC.ai[2];
    private int Misses => (int)NPC.ai[3];
    private int Animal => Variant & 3;
    internal bool Choosing => Part is Crossing.Passenger or Crossing.Stowaway;
    internal bool Leaving => Part == Crossing.Depart;
    private bool Catching => Part is >= Crossing.Leap and <= Crossing.Crest;
    private int Course => (int)Part - (int)Crossing.Leap;
    private static int slot = -1;
    private static Asset<Texture2D> lights;
    private Crossing? lastPart;
    private int lastMisses;
    internal static ForestFerry Vessel => (uint)slot < Main.maxNPCs &&
        Main.npc[slot] is { active: true, ModNPC: ForestFerry boat } ? boat : null;
    internal static int Dock(int i) => 1094 + i * 16;
    internal static Color Ink(int i) => i switch
    {
        0 => new Color(139, 238, 255), 1 => new Color(255, 148, 83),
        2 => new Color(255, 110, 157), _ => new Color(204, 169, 255)
    };
    internal static string Text(string key, params object[] values) => Language.GetTextValue(Key + key, values);
    internal static string Hint => ForestJourney.Reached(ForestBeat.Ferry) ? Text("Crossed") :
        Vessel is { } boat ? boat.Instruction : Text("Wake");
    private string Instruction => Part == Crossing.Passenger ?
        Text("Passenger", Text("Animal" + Animal)) : Text(Part.ToString());

    public override string LocalizationCategory => "ForestFerry.NPCs";
    public override string Texture => Art + Name;

    public override void Load()
    {
        if (!Main.dedServ)
            lights = ModContent.Request<Texture2D>(Art + "FerryLights");
    }

    public override void Unload()
    {
        lights = null;
        slot = -1;
    }

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 6;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.NoMultiplayerSmoothingByType[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.width = 246;
        NPC.height = 112;
        NPC.aiStyle = -1;
        NPC.lifeMax = 100;
        NPC.npcSlots = NPC.knockBackResist = 0;
        NPC.friendly = NPC.noGravity = NPC.noTileCollide = NPC.dontTakeDamage = NPC.netAlways = true;
    }
    public override bool CanChat() => false;
    public override bool CheckActive() => false;

    internal static void Appear()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Vessel != null || !ForestWorld.Cursed)
            return;
        foreach (Player p in Main.ActivePlayers)
            if (ForestWorld.Online(p) && p.Center.X < 1175 * 16)
            {
                int variant = Main.rand.Next(12);
                slot = NPC.NewNPC(new EntitySource_Misc("ForestFerry"), 1158 * 16, 444 * 16,
                    ModContent.NPCType<ForestFerry>(), ai2: variant);
                if ((uint)slot < Main.maxNPCs)
                    Main.npc[slot].netUpdate = true;
                break;
            }
    }

    internal int Shadow(int index)
    {
        int change = (index + 1 + Variant / 4) % 4;
        return Part == Crossing.Passenger || Part == Crossing.Stowaway && index == Animal ? change : index;
    }

    private bool Right(int i) => Part == Crossing.Passenger ? Shadow(i) == Animal : i == Animal;

    internal static void Choose(Player player, byte i)
    {
        if (i > 3 || Vessel is not { Choosing: true } boat || boat.Age < 20 ||
            ForestJourney.Reached(ForestBeat.Ferry) ||
            !player.WithinRange(Feet(Dock(i)), 180))
            return;
        Tile t = Main.tile[Dock(i), Floor - 3];
        if (!t.HasUnactuatedTile || t.TileType != ModContent.TileType<ReedIdol>())
            return;
        if (!boat.Right(i))
        {
            boat.NPC.ai[3]++;
            boat.NPC.netUpdate = true;
            return;
        }
        if (boat.Part == Crossing.Passenger)
            boat.NPC.ai[2] = (i + 1 + Main.rand.Next(3)) % 4 + 4 * Main.rand.Next(3);
        boat.Advance();
    }

    private void Advance()
    {
        NPC.ai[0]++;
        NPC.ai[1] = NPC.ai[3] = 0;
        NPC.netUpdate = true;
    }

    private static float Ease(float t) => MathHelper.SmoothStep(0, 1, Math.Clamp(t, 0, 1));

    // Each jump lands on a lower or upper ledge. Waiting at one end works,
    // while a good jump can intercept a lantern in mid-air.
    private Vector2 Fish(int t)
    {
        const float period = 166;
        float s = MathF.Cos(t * MathHelper.TwoPi / period);
        Vector2 dock = Course switch { 0 => Feet(1144, 441), 1 => Feet(1115, 436), _ => Feet(1090, 431) };
        return dock + new Vector2(s * 140, 66 - 111 * (1 - s * s));
    }

    public override void AI()
    {
        slot = NPC.whoAmI;
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (!ForestStory.Exploring || ForestJourney.Reached(ForestBeat.Ferry))
        {
            ForestStory.Remove(NPC);
            return;
        }

        NPC.timeLeft = 300;
        NPC.velocity = Vector2.Zero;
        ++NPC.ai[1];
        Vector2 wait = Feet(1118, 433);
        NPC.Center = Part switch
        {
            Crossing.Wake => Vector2.Lerp(Feet(1158, 444), wait, Ease(Age / 132f)),
            Crossing.Stowaway => Vector2.Lerp(wait, Feet(1118, 430), Ease(Age / 50f)),
            Crossing.Leap => Vector2.Lerp(Feet(1118, 430), Feet(1105, 427), Ease(Age / 75f)),
            Crossing.Current => Vector2.Lerp(Feet(1105, 427), Feet(1118, 422), Ease(Age / 75f)),
            Crossing.Crest => Vector2.Lerp(Feet(1118, 422), Feet(1118, 430), Ease(Age / 75f)),
            Crossing.Depart => Vector2.Lerp(Feet(1118, 430), Feet(GateX, 424), Ease(Age / 180f)),
            _ => wait
        };
        if (Main.netMode != NetmodeID.Server)
            Effects();
        if (!authority)
            return;
        if (Part == Crossing.Wake && Age >= 132)
            Advance();
        else if (Catching && Age > 15)
        {
            foreach (Player p in Main.ActivePlayers)
                if (ForestWorld.Online(p) && p.Hitbox.ClosestPointInRect(Fish(Age)).WithinRange(Fish(Age), 51))
                {
                    Advance();
                    break;
                }
            if (Age % 166 == 0)
                NPC.netUpdate = true;
        }
        else if (Part == Crossing.Depart && Age >= 168)
        {
            ForestJourney.Finish(ForestBeat.Ferry);
            ForestStory.Remove(NPC);
        }
    }

    private void Effects()
    {
        if (!Main.LocalPlayer.WithinRange(Feet(1118, 440), 1550))
            return;
        if (lastPart != Part)
        {
            JourneyCard.Show(Text("Title"), Instruction, Ink(Part == Crossing.Passenger ? Animal : 0));
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -.56f + (int)Part * .17f }, NPC.Center);
            lastPart = Part;
            lastMisses = 0;
        }
        if (lastMisses != Misses)
        {
            lastMisses = Misses;
            JourneyCard.Show(Text("Ripple"), Instruction, Ink(2));
            SoundEngine.PlaySound(SoundID.Splash with { Pitch = -.35f }, Main.LocalPlayer.Center);
        }
        if (Choosing && (Misses >= 2 || Age > 60 * 42) && Age % 5 == 0)
        {
            for (int i = 0; i < 4; i++)
                if (Right(i))
                    ForestGuide.Spark(Feet(Dock(i), Floor + 4) + new Vector2(Main.rand.Next(-25, 26), 0), -Vector2.UnitY * 3, Ink(0));
        }
        Lighting.AddLight(NPC.Center, .65f, .87f, 1f);
        if (Catching)
        {
            Lighting.AddLight(Fish(Age), 1.15f, .68f, .12f);
            if (Age % 3 == 0)
                ForestGuide.Spark(Fish(Age) + Main.rand.NextVector2Circular(10, 10), -Vector2.UnitY, Color.Gold);
        }
        if (Part == Crossing.Depart)
        {
            ForestGuide.Spark(NPC.Center + Main.rand.NextVector2Circular(105, 49), Vector2.UnitY * 1.9f, Ink(Age % 4));
            if (Age == 135)
                SoundEngine.PlaySound(SoundID.DD2_BetsySummon with { Pitch = -.47f, Volume = .58f }, NPC.Center);
        }
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || ForestJourney.Reached(ForestBeat.Ferry) || !lights.IsLoaded)
            return false;
        var boat = TextureAssets.Npc[Type].Value;
        var glyph = lights.Value;
        float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 2);
        Vector2 pos = NPC.Center - screenPos + Vector2.UnitY * bob * 6;
        float glow = Part == Crossing.Depart ? 1 - Ease((Age - 120) / 48f) : 1;
        batch.Draw(boat, pos, boat.Frame(1, 6, 0, Age / 8 % 6), Color.White * glow,
            bob * .026f, new Vector2(boat.Width / 2, boat.Height / 12), 1, 0, 0);
        if (Part == Crossing.Passenger)
            batch.Draw(glyph, pos + new Vector2(-10, -17), glyph.Frame(5, 1, Animal),
                Color.White, 0, new Vector2(32), .98f, 0, 0);
        if (Catching)
        {
            Rectangle fish = glyph.Frame(5, 1, 4);
            for (int n = 6; n >= 0; n--)
            {
                int t = Age - n * 3;
                Vector2 at = Fish(t), v = Fish(t + 1) - at;
                batch.Draw(glyph, at - screenPos, fish, Color.White * (n == 0 ? 1 : .30f - n * .04f),
                    v.ToRotation(), new Vector2(32), 1 - n * .065f, v.X < 0 ? SpriteEffects.FlipVertically : 0, 0);
            }
        }
        if (Part == Crossing.Depart)
            for (int i = 0; i < 17; i++)
            {
                float t = Math.Max(0, Age - i * 4);
                Vector2 at = pos + new Vector2(12 * i + 13 * MathF.Sin(i + t * .1f), MathF.Sin(t * .05f + i) * 23 + t * .31f);
                batch.Draw(glyph, at, glyph.Frame(5, 1, i % 4), Color.White * glow, .3f * MathF.Sin(i + t * .08f),
                    new Vector2(32), .52f * Ease(t / 14f), 0, 0);
            }
        return false;
    }
}
