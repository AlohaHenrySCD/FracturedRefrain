using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class CrownRider : ModPlayer
{
    public override void PreUpdateMovement()
    {
        if (!ForestStory.Exploring || !ForestCrown.Blowing || Player.dead ||
            Player.CCed || Player.controlDown || Player.grappling[0] != -1)
            return;

        // A deliberate jump catches the tailwind. Walking off the edge
        // drops onto the wide catch deck and allows another attempt.
        // Free flight after the ending only catches wind while holding Up.
        if (ForestWorld.Resolved && !Player.controlUp)
            return;
        if (ForestCrown.Woven && Player.controlRight && Player.Center.X >= 779 * 16 &&
            Player.Center.X < 797 * 16 && Player.Bottom.Y < 240 * 16 && Player.Bottom.Y > 227 * 16)
            Player.velocity.X = Math.Max(Player.velocity.X, 10.5f);
        if (!Player.controlUp)
            return;

        foreach (var jet in ForestCrown.Jets)
            if (BreezeVent.On(jet.X) && Math.Abs(Player.Center.X - (jet.X * 16 + 8)) <= 44 &&
                Player.Bottom.Y > jet.Top * 16 + 3 && Player.Bottom.Y <= (jet.Floor + 1) * 16)
            {
                // Leave horizontal control to the player. Momentum carries the
                // last few feet through the platform. Release Up to drop out.
                Player.velocity.Y = Math.Min(Player.velocity.Y, -6.6f);
                return;
            }
    }
}

public sealed partial class ForestCrown
{
    internal static readonly (int X, int Floor, int Top)[] Jets = [
        (586, 414, 382), (594, 382, 350), (586, 350, 320),
        (765, 320, 288), (747, 284, 260), (777, 264, 240)
    ];

    private static readonly Color Gold = new(255, 204, 98), Foam = new(105, 255, 228), Rose = new(255, 145, 190);
    private Work seen;
    private byte lastThread;
    private bool ready, wasFinished;
    private int surge, weave, spoken;

    private void ResetEffects()
    {
        ready = false;
        surge = weave = spoken = 0;
    }

    public override void OnWorldUnload() => Main.tileRope[ModContent.TileType<ShuttleLine>()] = false;

    // Fireflies indicate the next turn. Never lead through a closed trunk or
    // past the suspended car while its shuttle is still missing.
    internal static void Guide(Vector2 observer)
    {
        if (!ForestJourney.Reached(ForestBeat.Stag))
            return;
        Point p = observer.ToTileCoordinates();
        Vector2 target;
        if (p.X < 601 && p.Y > 322)
        {
            if (!Blowing)
                target = Center(Knot.Bellows);
            else if (Lowered)
                target = Feet(Hollow, 317);
            else
                target = p.Y > 383 ? Feet(586, 380) : p.Y > 351 ? Feet(594, 348) : Feet(586, 317);
        }
        else if (!Lowered)
            target = Center(Knot.Winch);
        else if (p.Y > 325 && p.X is >= 613 and <= 663 && Has(Work.Amber))
            target = Feet(633, 317);
        else if (p.Y > 325 && p.X is >= 699 and <= 736)
            target = Feet(708, 317);
        else if (!Has(Work.Amber) && (p.X < 669 || Has(Work.Jade)))
            target = p.Y < 298 ? Feet(716, 304) : p.Y < 324 ? Feet(633, 327) : Center(Knot.Amber);
        else if (!Has(Work.Jade))
            target = p.Y > 314 ? Feet(p.X < 673 ? 666 : 704, 311) :
                p.Y > 290 ? Feet(716, 296) : Center(Knot.Jade);
        else if (!Woven)
            target = p.Y < 298 ? Feet(716, 304) : Center(Knot.Middle);
        else if (!Finished)
            target = p.Y > 290 ? Feet(765, p.X is >= 761 and <= 770 ? 286 : 316) :
                p.Y > 266 ? Feet(747, p.X is >= 744 and <= 750 ? 258 : 282) :
                p.Y > 246 ? Feet(777, p.X is >= 774 and <= 780 ? 238 : 262) : Center(Knot.Wheel);
        else
            target = p.Y < 245 && p.X < 825 ? Feet(828, 240) :
                p.Y < 305 && p.X > 760 ? Feet(835, 318) : Feet(Altar, Canopy);
        if (p.Y > 353 && Math.Abs(p.X - Hollow) > 10)
            return;
        Vector2 delta = target - observer;
        float length = delta.Length();
        if (length < 20)
            return;
        Vector2 dir = delta / length;
        for (float distance = 25 + Main.GameUpdateCount % 48 * 2; distance < Math.Min(length, 560); distance += 96)
            ForestGuide.Spark(observer + dir * distance, dir * 2f, Finished ? Foam : Gold);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || !ForestStory.Exploring || Main.gameMenu)
            return;
        Player player = Main.LocalPlayer;
        if (player.dead)
            return;
        Vector2 here = player.Center;
        Point p = here.ToTileCoordinates();
        bool near = p.X >= 571 && p.X <= 887 && p.Y < (p.X < 606 ? 443 : 353);
        if (ready && near)
            Changes(here);
        ready = true;
        seen = progress;
        wasFinished = Finished;
        lastThread = thread;

        if (!near || !ForestJourney.Reached(ForestBeat.Stag))
            return;

        if (!Finished)
        {
            void Once(int id, bool when, string hint)
            {
                if (!when || (spoken & 1 << id) != 0)
                    return;
                spoken |= 1 << id;
                Main.NewText(Text(hint), Color.Wheat);
            }
            Once(0, !Blowing && Math.Abs(p.X - Hollow) <= 8 && p.Y > 407, ForestWorld.Resolved ? "Mend" : "WindWelcome");
            Once(1, Blowing && !Lowered && p.Y > 345 && p.X < 600, "Ride");
            Once(2, Blowing && !Lowered && p.Y <= 325, "ToLine");
            Once(3, Lowered && !Has(Work.Amber) && p.X is >= 622 and <= 646 && p.Y < 325, "Below");
            Once(4, Lowered && !Woven && p.X is >= 669 and <= 704 && p.Y is > 293 and < 321, Has(Work.Both) ? "Rule" : "House");
            Once(5, Woven && p.X is >= 751 and <= 770 && p.Y is > 294 and <= 321, "Updraft");
            Once(6, !Open && p.X >= 827, "Sealed");
            Once(7, Woven && p.X is >= 770 and <= 787 && p.Y < 246, ForestWorld.Resolved ? "FreeFlight" : "Tailwind");
        }
        if (Main.GameUpdateCount % 5 == 0)
        {
            if (Finished && here.WithinRange(Center(Knot.Wheel), 900))
            {
                // Amber and jade follow opposite sail tips. The eight frames
                // make a quarter turn in 48 ticks.
                Vector2 hub = Center(Knot.Wheel) - Vector2.UnitY * 160;
                float angle = Main.GameUpdateCount % 192 * (MathHelper.TwoPi / 192);
                Vector2 tip = angle.ToRotationVector2() * 98;
                Vector2 drift = (angle + MathHelper.PiOver2).ToRotationVector2();
                ForestGuide.Spark(hub + tip, drift, Gold);
                ForestGuide.Spark(hub - tip, -drift, Foam);
            }
            for (int i = 0; i < Sites.Length; i++)
            {
                Vector2 at = Center((Knot)i);
                if (!here.WithinRange(at, 790) || !Available((Knot)i))
                    continue;
                float angle = Main.GameUpdateCount * .043f + i;
                Vector2 offset = new(MathF.Cos(angle) * 30, MathF.Sin(angle) * 23);
                ForestGuide.Spark(at + offset, -Vector2.UnitY, Gold);
            }
            foreach (var jet in Jets)
            {
                if (!BreezeVent.On(jet.X) || !here.WithinRange(Feet(jet.X, (jet.Floor + jet.Top) / 2), 930))
                    continue;
                for (int i = 0; i < 9; i++)
                {
                    float t = (Main.GameUpdateCount + i * 20) % 180 / 180f;
                    float sway = t * 17 + i;
                    Vector2 gust = Feet(jet.X, jet.Floor) + new Vector2(MathF.Sin(sway) * 32, -t * (jet.Floor - jet.Top) * 16);
                    ForestGuide.Spark(gust, new Vector2(MathF.Cos(sway), -3.5f), Foam);
                }
            }
            if (Woven && here.WithinRange(Feet(788, 238), 910))
                for (int i = 0; i < 7; i++)
                {
                    float phase = (Main.GameUpdateCount + 15 * i) % 105 / 105f;
                    Vector2 gust = Feet(780, 239) + new Vector2(phase * 272, -76 * MathF.Sin(phase * MathF.PI) - i * 4);
                    ForestGuide.Spark(gust, new Vector2(5, -MathF.Cos(phase * MathF.PI)), Foam);
                }
        }
        if (weave > 0)
        {
            Vector2 spool = Feet(709, 320) + Vector2.UnitX * (72 - --weave) * 4;
            ForestGuide.Spark(spool, new Vector2(2, -2), Gold);
            ForestGuide.Spark(spool - new Vector2(0, 54), new Vector2(2, 1), Rose);
        }
        if (surge > 0)
        {
            float time = (180 - --surge) / 60f;
            Vector2 start = Center(Knot.Wheel), high = Feet(835, 251), low = Feet(835, 317), end = Feet(Altar, 319);
            Vector2 wave = time < 1 ? Vector2.Lerp(start, high, time) :
                time < 2 ? Vector2.Lerp(high, low, time - 1) : Vector2.Lerp(low, end, time - 2);
            for (int i = 0; i < 4; i++)
                ForestGuide.Spark(wave, (i * MathHelper.PiOver2 + time * 12).ToRotationVector2() * 3, Foam);
            if (surge == 0)
                Burst(end, Foam);
        }
    }

    private void Changes(Vector2 here)
    {
        if (!wasFinished && Finished)
        {
            Burst(Center(Knot.Wheel), Foam);
            if (!ForestWorld.Resolved)
                surge = 180;
            Main.NewText(Text(ForestWorld.Resolved ? "Mended" : "Water"), Foam);
            ReadLetter();
            return;
        }
        Work fresh = progress & ~seen;
        if (fresh != 0)
        {
            Knot knot = fresh.HasFlag(Work.Bridge) ? Knot.Middle :
                fresh.HasFlag(Work.Jade) ? Knot.Jade : fresh.HasFlag(Work.Amber) ? Knot.Amber :
                fresh.HasFlag(Work.Line) ? Knot.Winch : Knot.Bellows;
            Burst(Center(knot), Gold);
            if ((fresh & Work.Bridge) != 0)
                weave = 72;
            string line = Woven ? Text(ForestWorld.Resolved ? "Restrung" : "Woven") :
                fresh == Work.Wind ? Text("Ride") : Hint;
            Main.NewText(line, Gold);
            if (fresh == Work.Wind)
                spoken |= 2;
        }
        else if (lastThread != thread && here.WithinRange(Center(Knot.Middle), 670))
        {
            SoundEngine.PlaySound(SoundID.MenuTick, Center(Knot.Middle));
            int old = lastThread;
            for (Knot k = Knot.Left; k <= Knot.Right; k++, old /= 3)
                if (old % 3 != Digit(k))
                    for (int i = 0; i < 10; i++)
                        ForestGuide.Spark(Center(k), (MathHelper.TwoPi * i / 10).ToRotationVector2() * 2,
                            Digit(k) == (int)k - (int)Knot.Left ? Foam : Rose);
        }
    }

    internal static void ReadLetter() => JourneyCard.Show(Text("LetterTitle"), Text("Letter"), Gold);

    private static void Burst(Vector2 origin, Color color)
    {
        SoundEngine.PlaySound(SoundID.Item35, origin);
        for (int i = 0; i < 36; i++)
        {
            Vector2 direction = (i * MathHelper.TwoPi / 36).ToRotationVector2();
            ForestGuide.Spark(origin + direction * 12, direction * (3 + i % 3), color);
        }
    }
}
