using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class ForestVigil
{
    private static Asset<Texture2D> lamps;
    private int previous = -1, passengers, previousFail, pulse, echo = -1;
    private bool listening;

    public override void Load()
    {
        if (!Main.dedServ)
            lamps = ModContent.Request<Texture2D>(Art + "Embers");
    }

    public override void Unload()
    {
        slot = -1;
        lamps = null;
    }

    internal static Color Hue(int hand) => hand switch
    {
        0 => new Color(255, 149, 78),
        1 => new Color(93, 255, 198),
        _ => new Color(171, 170, 255)
    };

    // A strong beat repeats visually as well as audibly. If a player rejoins
    // mid-answer or forgets a long sequence the next drum breathes gently.
    private bool Help => Listening && (Retries >= 2 || Age >= Reply + 540);
    internal bool Bright(int hand) => Verse != Sailing &&
        (echo == hand && pulse > 0 || Help && Voice(Seats) == hand && Age % 60 < 20);

    private void Strike(int hand)
    {
        pulse = 21;
        echo = hand;
        Vector2 at = Stand(hand) - Vector2.UnitY * 53;
        var tone = hand switch { 0 => SoundID.DrumTomLow, 1 => SoundID.DrumTomMid, _ => SoundID.DrumTomHigh };
        SoundEngine.PlaySound(tone, at);
        for (int k = 0; k < 17; k++)
            ForestGuide.Spark(at, -Vector2.UnitY.RotatedByRandom(1.05) * Main.rand.NextFloat(1, 6), Hue(hand));
    }

    private static void Cue(string line, int color) =>
        JourneyCard.Show(Line("Title"), Line(line), Hue(color));

    private void Perform()
    {
        if (pulse > 0)
            pulse--;
        if (!Main.LocalPlayer.WithinRange(NPC.Center, Verse == Sailing ? 1200 : 609))
            return;
        bool repeat = Retries > previousFail;
        bool changed = Verse != previous || repeat;
        if (changed)
        {
            if (Verse == 0)
                Cue("Start", 1);
            else if (Verse == Sailing)
            {
                Cue("CastOff", 0);
                SoundEngine.PlaySound(SoundID.DrumCymbal1, NPC.Center);
            }
            else
                Cue(repeat ? "Retry" : "Call", repeat ? 0 : 1);
        }
        if (Seats > passengers && previous >= 0)
            Strike(Voice(Seats - 1));
        if (Playing && Age >= Call && Age < Reply && (Age - Call) % Beat == 0)
            Strike(Voice(Starts[Verse] + (Age - Call) / Beat));
        if (Listening && !listening)
            Cue("Answer", 2);
        if (Verse == Sailing)
        {
            if (Age % 2 == 0)
                ForestGuide.Spark(NPC.Center + new Vector2(Main.rand.Next(-154, 154), 37),
                    Main.rand.NextVector2Circular(2, 2) + Vector2.UnitX * 3, Hue(Age % 3));
        }
        Lighting.AddLight(NPC.Center, .94f, .61f, .36f);
        previous = Verse;
        passengers = Seats;
        previousFail = Retries;
        listening = Listening;
    }

    private static Vector2 Seat(int i) => new((i - 8) * 16, -37 + (i & 1) * 26 - .11f * (i - 8) * (i - 8));
    private Vector2 Position(int i, Vector2 hull, Vector2 screen)
    {
        float t = Main.GlobalTimeWrappedHourly;
        Vector2 awake = hull + Seat(i) - Vector2.UnitY * (3 * MathF.Sin(i + t * 4));
        if (Verse == Sailing)
        {
            // The last passenger wears the red scarf tied to the middle lantern.
            int lantern = i switch { 16 => 8, 8 => 16, _ => i };
            float lift = Ease((Age - Crossing - 47 - 3 * Math.Abs(lantern - 8)) / 99f);
            Vector2 home = Feet(Village - 16 + lantern * 2, PaperLantern.Row(lantern)) - Vector2.UnitX * 8 - screen;
            return Vector2.Lerp(awake, home, lift) - Vector2.UnitY * (MathF.Sin(lift * MathF.PI) * 88);
        }
        if (i < Seats)
            return awake;
        float a = i * MathHelper.TwoPi / 17 + t * .24f;
        return hull + new Vector2(MathF.Cos(a) * 194, -88 + MathF.Sin(a) * 62);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !ForestWorld.Resolved || !lamps.IsLoaded)
            return false;

        float t = Main.GlobalTimeWrappedHourly;
        bool sailing = Verse == Sailing;
        float alpha = sailing ? 1 - Ease((Age - Crossing - 104) / 92f) : 1;
        Vector2 at = NPC.Center - screenPos + Vector2.UnitY * (6 * MathF.Sin(t * 1.7f));
        Color gold = ForestWorld.Rescued ? new Color(182, 183, 254) : Color.White;
        Texture2D hull = TextureAssets.Npc[Type].Value;
        for (int seat = 0; seat < 17; seat++)
        {
            // Nine behind, eight in front. Leave the child's red scarf visible.
            int i = seat < 9 ? seat * 2 : (seat - 9) * 2 + 1;
            Vector2 p = Position(i, at, screenPos);
            Color lamp = Hue(Voice(i));
            float power = i < Seats ? 1 : .62f;
            ForestPuppet.Piece(batch, 12, p, 0, new Vector2(i < Seats ? .65f : .4f),
                new Color(lamp.R, lamp.G, lamp.B, (byte)0) * (power * alpha));
            batch.Draw(lamps.Value, p, lamps.Value.Frame(7, 1, i == 16 ? 6 : i % 3), gold * (power * alpha),
                MathF.Sin(i + t * 2) * .11f, new Vector2(24), i < Seats ? .83f : .64f, 0, 0);
        }
        batch.Draw(hull, at, null, gold * alpha, MathF.Sin(t * 1.3f) * .014f, hull.Size() * .5f, 1f, 0, 0);
        if (!sailing)
        {
            for (int hand = 0; hand < 3; hand++)
            {
                Vector2 tap = Stand(hand) - screenPos - Vector2.UnitY * 55;
                bool light = Bright(hand);
                float k = light ? 1 : .34f;
                if (light || Verse == 0 || Listening)
                {
                    Color c = Hue(hand);
                    ForestPuppet.Piece(batch, 12, tap, 0, new Vector2(.75f), new Color(c.R, c.G, c.B, (byte)0) * k);
                }
                if (light)
                {
                    float u = echo == hand ? pulse / 21f : .36f;
                    batch.Draw(lamps.Value, tap - Vector2.UnitY * (48 + 31 * (1 - u)),
                        lamps.Value.Frame(7, 1, hand + 3), Color.White,
                        0, new Vector2(24), .85f + u * .37f, 0, 0);
                }
            }
        }
        return false;
    }
}
