using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;
using static FracturedRefrain.Common.CursedForest.ForestVigil;

namespace FracturedRefrain.Common.CursedForest;

// The crossing belongs to the world. Seeing the village answer it belongs to
// each visitor, even one who stayed behind or joined after the ship had gone.
[Autoload(Side = ModSide.Client)]
public sealed class ForestHomecoming : ModSystem
{
    private static int lights, shutters;
    private const int First = 12, Interval = 6, Last = First + Interval * 8;

    public override void ClearWorld() => lights = shutters = 0;

    internal static bool Lit(int index) => Finished && (ForestWorld.Slain || index == 8) &&
        (Main.dedServ || lights >= First + Math.Abs(index - 8) * Interval);

    internal static bool Shuttered(int x) => ForestWorld.Rescued && Math.Abs(x - Village) < 70 &&
        (Main.dedServ || shutters >= (x < Village ? 43 : 1));

    public override void PostUpdateEverything()
    {
        if (!ForestStory.Exploring || !ForestWorld.Resolved || Main.gameMenu ||
            !ForestWorld.Online(Main.LocalPlayer))
            return;

        Vector2 square = Feet(Village, Floor - 14);
        if (!Main.LocalPlayer.WithinRange(square, 1250))
            return;
        if (ForestWorld.Rescued && shutters < 43)
        {
            if (++shutters is 1 or 43)
                SoundEngine.PlaySound(SoundID.DoorClosed with { Pitch = -.42f },
                    square + Vector2.UnitX * (shutters == 1 ? 680 : -680));
        }
        if (!Finished || lights > Last || Boat is { SailingToVillage: true } ||
            !Main.LocalPlayer.WithinRange(square, 635))
            return;

        // Wait for this client's section before starting the waves of light.
        Tile cord = Main.tile[Village, PaperLantern.Row(8)];
        if (!cord.HasTile || cord.TileType != ModContent.TileType<PaperLantern>())
            return;
        ++lights;
        if (lights == Last + 1)
        {
            JourneyCard.Show(Line("Title"), Line(ForestWorld.Slain ? "Welcome" : "One"),
                Hue(ForestWorld.Slain ? 0 : 2));
            return;
        }
        if (lights < First || (lights - First) % Interval != 0)
            return;
        int offset = (lights - First) / Interval;
        if (!ForestWorld.Slain && offset > 0)
            return;
        if (offset % 4 == 0)
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -.45f + offset * .06f, Volume = .54f }, square);
        Ignite(8 + offset);
        if (offset > 0)
            Ignite(8 - offset);
    }

    private static void Ignite(int index)
    {
        Vector2 lamp = Feet(Village - 16 + index * 2, PaperLantern.Row(index)) - Vector2.UnitX * 8;
        for (int i = 0; i < 12; i++)
            ForestGuide.Spark(lamp + Main.rand.NextVector2Circular(10, 10),
                Vector2.UnitY.RotatedByRandom(1.23f) * Main.rand.NextFloat(.8f, 4), i % 2 == 0 ? Color.Gold : Hue(index % 3));
    }
}
