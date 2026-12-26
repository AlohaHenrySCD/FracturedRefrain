using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class ForestStag
{
    private string shown;

    private void Effects()
    {
        Player local = Main.LocalPlayer;
        if (!local.WithinRange(ForestMap.Feet(954, Road), 1870))
            return;
        Lighting.AddLight(NPC.Bottom - Vector2.UnitY * 167, 1f, .63f, .25f);
        if (!Inside(local) || local.dead)
        {
            shown = null;
            return;
        }

        if (Fighting && shown != Hint)
        {
            shown = Hint;
            JourneyCard.Show(Language.GetTextValue(Key + "Title"), Language.GetTextValue(Key + "Cue" + Hint), Gold);
            SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -.53f + (int)Route * .14f }, local.Center);
        }
        if (Move == Motion.Wake && Age == 68)
            SoundEngine.PlaySound(SoundID.DD2_BetsySummon with { Volume = .55f, Pitch = -.4f }, NPC.Center);
        if ((Charging || Jumping || Move == Motion.Canter) && Age == Warning)
            SoundEngine.PlaySound(SoundID.DD2_WyvernDiveDown with { Volume = .75f, Pitch = -.43f }, NPC.Center);
        if (Age == Impact && (Charging || Jumping || Move == Motion.Release) ||
            Move == Motion.Fall && Age == 46 || Move == Motion.Stomp && (Age == 47 || Age == 127 - tempo * 7))
        {
            SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = -.78f }, NPC.Bottom);
            for (int i = 0; i < 22; i++)
            {
                var arc = Main.rand.NextVector2Circular(9, 7);
                arc.Y = -Math.Abs(arc.Y);
                ForestGuide.Spark(NPC.Bottom + Vector2.UnitX * arc.X * 4, arc,
                    Move is Motion.Release or Motion.Ram or Motion.Buck ? Jade : Gold);
            }
        }
        if (Move == Motion.Release && Age > Impact && Age < Impact + 102 && Age % 2 == 0)
        {
            Vector2 at = ForestMap.Feet(894, Road) + new Vector2(Main.rand.Next(-73, 74), -(Age - Impact) * 4);
            ForestGuide.Spark(at, Main.rand.NextVector2Circular(3, 4), Jade);
        }
        if (Move == Motion.Rest && Main.GameUpdateCount % 15 == 0)
            ForestGuide.Spark(NPC.Bottom + new Vector2(-7, -213), new Vector2(-.4f, -1.2f), Gold);
        if (Move == Motion.Fall && Age > 34 && Age % 2 == 0)
            ForestGuide.Spark(NPC.Center + Main.rand.NextVector2Circular(67, 52), -Vector2.UnitY * 2, Rose);
    }

    private void DrawSignals(SpriteBatch batch, Vector2 screen)
    {
        if (Charging && Age <= Warning)
        {
            Vector2 shift = new Vector2(NPC.spriteDirection * 56, -20) - screen;
            ForestInk.Line(batch, start + shift, end + shift, 40, Rose * .18f);
            ForestInk.Guide(batch, start + shift, end + shift, Rose, Age / (float)Warning);
        }
        if (Jumping && Age <= Impact)
        {
            Vector2 zone = end - screen;
            ForestInk.Line(batch, zone - Vector2.UnitX * 70, zone + Vector2.UnitX * 70, 7, Rose);
            ForestInk.Guide(batch, zone - Vector2.UnitY * 174, zone, Rose, Math.Min(1, Age / (float)Warning));
            for (int j = 2; j < Travel; j += 3)
            {
                Vector2 dot = Position(Warning + j) - screen;
                ForestInk.Line(batch, dot - Vector2.UnitX * 2, dot + Vector2.UnitX * 2, 4, Rose);
            }
        }
        if (Striking)
        {
            Vector2 touch = Contact.Center.ToVector2() - screen;
            Vector2 half = Vector2.UnitX * (Contact.Width / 2);
            ForestInk.Line(batch, touch - half, touch + half, Contact.Height, Rose * .32f);
            ForestInk.Line(batch, touch - half, touch + half, 5, Color.Moccasin);
        }

        if (!Fighting || !Inside(Main.LocalPlayer))
            return;
        float bob = 4 * MathF.Sin(Main.GlobalTimeWrappedHourly * 4);
        int frame = 0;
        Vector2 mark;
        if (Move is Motion.Ram or Motion.Buck && Age < Impact)
        {
            mark = end - Vector2.UnitY * 51;
            frame = 1;
        }
        else if (Lamp >= 0)
            mark = Beacon(Lamp) - Vector2.UnitY * 60;
        else if (Route == Path.Escort)
            mark = Escort;
        else if (Route is Path.LowKnot or Path.HighKnot)
            mark = Knot - Vector2.UnitY * 22;
        else
        {
            mark = Move == Motion.Canter ? Saddle : Beacon(2);
            frame = Move == Motion.Canter && Age >= Warning - 12 ? 0 : 2;
        }

        Texture2D moth = ModContent.Request<Texture2D>(Art + "StagTrail").Value;
        Rectangle cut = moth.Frame(4, 3, (int)(Main.GameUpdateCount / 6 % 4), frame);
        Vector2 center = mark - screen;
        Color glow = frame switch { 1 => Rose, 2 => Jade, _ => Gold };
        if (Lamp == -1)
        {
            float fraction = Route is Path.LowKnot or Path.HighKnot ? Progress / LockTime : 1;
            float radius = Route == Path.Escort ? 125 : Route == Path.Saddle ? 52 : 43;
            for (int i = 0; i < 36; i++)
            {
                Vector2 d = (i * MathHelper.TwoPi / 36).ToRotationVector2();
                Color light = i < 36 * fraction ? glow : Color.DarkGoldenrod;
                ForestInk.Line(batch, center + d * (radius - 3), center + d * radius, 4, light);
            }
        }
        batch.Draw(moth, center + Vector2.UnitY * bob, cut, Color.White, 0, new(48), .66f, SpriteEffects.None, 0);

        // If the next lamp is two screens away, a small moth near the player
        // points to it. The big one stays on the actual interaction target.
        Vector2 delta = mark - Main.LocalPlayer.Center;
        if (delta.LengthSquared() > 440 * 440)
        {
            Vector2 at = Main.LocalPlayer.Center - screen + delta.SafeNormalize(Vector2.UnitX) * (104 + bob);
            batch.Draw(moth, at, cut, Color.White, delta.ToRotation() - MathHelper.PiOver2,
                new(48), .51f, SpriteEffects.None, 0);
        }
    }
}
