using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;
using static FracturedRefrain.Common.CursedForest.Prologue.ShoreMemory;

namespace FracturedRefrain.Common.CursedForest.Prologue;

internal enum ScarfPlace { Trunk, Bird, Oar }

// Each arrival gets a fresh glimpse of the crossing, including late joiners.
// A companion can leave immediately, without taking the scarf out of our hands.
[Autoload(Side = ModSide.Client)]
public sealed class PaperLanding : ModSystem
{
    internal const string Key = "Mods.FracturedRefrain.ForestPrologue.";
    internal static ScarfPlace Scarf { get; private set; }
    private static readonly Color Silk = new(255, 161, 103);
    private int arrival;
    private Dust courier;

    public override void ClearWorld()
    {
        Scarf = ScarfPlace.Trunk;
        arrival = 0;
        courier = null;
    }

    public override void PostUpdateEverything()
    {
        if (!ForestStory.Exploring || Main.gameMenu || !ForestWorld.Online(Main.LocalPlayer))
            return;
        Player player = Main.LocalPlayer;
        if (arrival < 16 * 12 && player.WithinRange(Child, 1050))
        {
            // The seventeenth stays on her trunk. Only start once the actual
            // deck section exists, even when joining a previously saved forest.
            Tile part = Main.tile[Trunk, DeckY - 1];
            if (!part.HasTile || part.TileType != ModContent.TileType<ShoreMemory>())
                return;
            if (arrival == 12)
                SoundEngine.PlaySound(SoundID.Seagull with { Volume = .38f }, Child);
            if (arrival % 12 == 0)
                PaperFolk.Ashore(arrival / 12);
            arrival++;
        }

        if (Scarf == ScarfPlace.Bird && OnTrail(player))
        {
            // Dust can be recycled under heavy load. The oar remains usable
            // even if there is no room for a single paper bird.
            if (courier == null || !courier.active || courier.type != ModContent.DustType<PaperFolk>() ||
                courier.customData is not null)
                courier = PaperFolk.Fly(player);
        }
        else if (Scarf == ScarfPlace.Trunk && player.WithinRange(Child, 470) && Main.GameUpdateCount % 12 == 0)
            ForestGuide.Spark(Child + new Vector2(Main.rand.Next(-13, 14), -20), -Vector2.UnitY, Silk);
    }

    internal static bool OnTrail(Player p) => p.Center.X >= OarTip.X - 90 && p.Center.X <= Child.X + 510 &&
        p.Center.Y > (Floor - 38) * 16 && p.Center.Y < (Floor + 4) * 16;

    internal static void Visit(bool oar)
    {
        string line;
        bool change = false;
        if (!oar && Scarf == ScarfPlace.Trunk)
        {
            Scarf = ScarfPlace.Bird;
            line = "Request";
            change = true;
        }
        else if (oar && Scarf == ScarfPlace.Bird)
        {
            Scarf = ScarfPlace.Oar;
            line = "Reply";
            change = true;
        }
        else if (oar)
            line = Scarf == ScarfPlace.Oar ? "Reply" : ForestWorld.Resolved ? "Bridge" : "Carving";
        else
            line = Scarf == ScarfPlace.Oar ? "Fare" : "Reminder";

        string heading = oar ? "Oar" : Scarf == ScarfPlace.Oar ? "Ticket" : "Child";
        JourneyCard.Show(Language.GetTextValue(Key + heading), Language.GetTextValue(Key + line), Silk);
        if (!change)
            return;
        Vector2 at = oar ? OarTip : Child;
        SoundEngine.PlaySound(oar ? SoundID.Item35 with { Volume = .56f } :
            SoundID.Seagull with { Volume = .42f, Pitch = .2f }, at);
        for (int k = 0; k < 14; k++)
            ForestGuide.Spark(at + Main.rand.NextVector2Circular(12, 12),
                Main.rand.NextVector2Circular(2.3f, 2.3f) - Vector2.UnitY, k % 2 == 0 ? Silk : Color.LightYellow);
    }
}
