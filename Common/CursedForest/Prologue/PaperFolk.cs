using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;
using static FracturedRefrain.Common.CursedForest.Prologue.ShoreMemory;

namespace FracturedRefrain.Common.CursedForest.Prologue;

// Temporary cutouts in the native particle layer. Four families walk off the
// deck, jump over the bow and unfold into seabirds just above the tideline.
public sealed class PaperFolk : ModDust
{
    private const int Size = 48, Gull = 4, Courier = 5;
    private static readonly Vector2 Plank = Feet(Shore - 10, DeckY);
    // ModDust draws from (4, 4) within each frame. Anchor paper feet to the deck.
    private const int Center = Size / 2 - 4;
    private static readonly Vector2 Heel = new(-Center, 4 - Size);

    internal static void Ashore(int seat)
    {
        Dust d = Dust.NewDustPerfect(Plank + Heel, ModContent.DustType<PaperFolk>(), Vector2.Zero);
        d.customData = seat;
        d.frame = new Rectangle(0, seat % Gull * Size, Size, Size);
        d.scale = 1;
    }

    internal static Dust Fly(Player player)
    {
        Vector2 at = player.WithinRange(Child, 300) ? Child : player.Top;
        Dust d = Dust.NewDustPerfect(at - new Vector2(Center), ModContent.DustType<PaperFolk>(), Vector2.Zero);
        d.frame = new Rectangle(0, Courier * Size, Size, Size);
        d.scale = 1;
        return d;
    }

    public override bool Update(Dust dust)
    {
        if (!ForestStory.Exploring || !ForestWorld.Online(Main.LocalPlayer))
            dust.active = false;
        else if (dust.customData is int seat)
            March(dust, seat);
        else
            Guide(dust);
        return false;
    }

    private static void March(Dust d, int seat)
    {
        int t = ++d.alpha;
        if (t >= 142)
        {
            d.active = false;
            return;
        }
        float jump = Math.Clamp((t - 24) / 48f, 0, 1);
        float rise = Math.Max(0, t - 76);
        d.position = Plank + Heel + new Vector2(-3 * t - rise, 80 * jump * jump - 620 * jump * (1 - jump)
            - rise * (1.8f + (seat % 4) * .58f));
        if (t < 78)
            d.frame = new Rectangle(t / 4 % 6 * Size, seat % Gull * Size, Size, Size);
        else
        {
            d.frame = new Rectangle(t / 5 % 6 * Size, Gull * Size, Size, Size);
            if (t == 78)
                ForestGuide.Spark(d.position + new Vector2(Center), -Vector2.UnitY * 2, Color.Wheat);
        }
    }

    private static void Guide(Dust d)
    {
        Player player = Main.LocalPlayer;
        if (PaperLanding.Scarf != ScarfPlace.Bird || !PaperLanding.OnTrail(player))
        {
            d.active = false;
            return;
        }

        // Keep a little ahead of the player, then circle the paddle until tied.
        float t = (float)(Main.GameUpdateCount % 180) * MathHelper.TwoPi / 180;
        float x = Math.Clamp(player.Center.X - 135, OarTip.X, Child.X);
        float y = MathHelper.SmoothStep(OarTip.Y - 46, Math.Min(player.Top.Y - 66, Child.Y - 15),
            Math.Clamp((x - OarTip.X) / 140, 0, 1));
        Vector2 target = new(x + MathF.Cos(t) * 19 - Center, y + MathF.Sin(2 * t) * 12 - Center);
        d.position = Vector2.Lerp(d.position, target, .12f);
        d.frame = new Rectangle((int)(Main.GameUpdateCount / 5 % 6) * Size, Courier * Size, Size, Size);
        Vector2 center = d.position + new Vector2(Center);
        Lighting.AddLight(center, .78f, .36f, .20f);
        if (Main.GameUpdateCount % 6 == 0)
            ForestGuide.Spark(center, Vector2.UnitY, Color.Coral);
    }

    public override Color? GetAlpha(Dust dust, Color lightColor)
    {
        if (dust.customData == null)
            return Color.White;
        float fade = Math.Clamp(Math.Min(dust.alpha, 142 - dust.alpha) / 15f, 0, 1);
        return Color.Lerp(Color.LightGoldenrodYellow, lightColor, .15f) * (.83f * fade);
    }
}
