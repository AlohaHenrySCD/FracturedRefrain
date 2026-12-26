using System;
using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void Playhouse()
    {
        Clear(86, 167, Floor - 38, Floor);
        Prop<TheatreCanopy>(ForestPlayhouse.Center, Floor);
        for (int i = 0; i < ForestMusicBox.Count; i++)
        {
            int x = ForestPlayhouse.Panel(i);
            Clear(x - 4, x + 4, Floor - 12, Floor - 1);
            Prop<PaperTheatre>(x, Floor - 1, i);
        }
    }
}

// Hand-cranked shadow plays. A traveller can listen without changing anyone
// else's music. The only physical transaction is an ordinary crafting recipe.
public sealed class ForestPlayhouse : ModSystem
{
    internal const int Center = 127;
    internal const string Art = "FracturedRefrain/Common/CursedForest/Theatre/";
    private const string Key = "Mods.FracturedRefrain.ForestTheatre.";
    internal static int Panel(int i) => 99 + 11 * i;
    internal static int Playing { get; private set; } = -1;
    private bool invited;
    internal static string Line(string key) => Language.GetTextValue(Key + key);

    public override void AddRecipes()
    {
        var docked = new Condition(Language.GetText(Key + "Docked"), () => ForestWorld.Active && ForestVigil.Finished);
        for (int i = 0; i < ForestMusicBox.Count; i++)
            Recipe.Create(ForestMusicBox.ItemFor(i))
                .AddIngredient(ItemID.MusicBox)
                .AddTile<PaperTheatre>()
                .AddCondition(docked)
                .Register();
    }

    public override void ClearWorld()
    {
        Playing = -1;
        invited = false;
    }

    internal static void Listen(int index)
    {
        if (Main.dedServ || !ForestStory.Exploring || (uint)index >= ForestMusicBox.Count)
            return;
        if (!ForestVigil.Finished)
        {
            JourneyCard.Show(Line("Title"), Line("Drums"), Color.LightSkyBlue);
            return;
        }
        Playing = Playing == index ? -1 : index;
        string caption = Playing switch
        {
            -1 => "Record",
            2 when ForestJourney.Reached(ForestBeat.StagSaved) => "House",
            5 when ForestWorld.Rescued => "Scarf",
            _ => "Act" + index
        };
        JourneyCard.Show(Lang.GetItemNameValue(ForestMusicBox.ItemFor(index)), Line(caption), Color.Wheat);
        SoundEngine.PlaySound(SoundID.Mech with { Pitch = .25f, Volume = .55f }, Feet(Panel(index)));
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || !ForestWorld.Active)
            return;
        Player me = Main.LocalPlayer;
        if (!ForestVigil.Finished || me.dead || !me.WithinRange(Feet(Center, Floor - 8), 930))
        {
            Playing = -1;
            return;
        }
        if (!invited && !Main.gameMenu && me.WithinRange(Feet(Center, Floor - 7), 725))
        {
            invited = true;
            JourneyCard.Show(Line("Title"), Line("Record"), Color.Wheat);
        }
    }
}

public sealed class TheatreCanopy() : ForestFixture(82, 38, true)
{
    public override string Texture => ForestPlayhouse.Art + Name;
    public override string LocalizationCategory => "ForestTheatre.Tiles";
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        int dx = Math.Abs(i - ForestPlayhouse.Center);
        if (j == Floor - 25 && dx is 0 or 20)
            (r, g, b) = (.59f, 1f, 1f);
        if (j == Floor - 17 && dx is 11 or 30 or 39)
            (r, g, b) = (1.20f, .72f, .33f);
    }
}

public sealed class PaperTheatre() : ForestFixture(9, 11, true)
{
    public override string Texture => ForestPlayhouse.Art + Name;
    public override string LocalizationCategory => "ForestTheatre.Tiles";
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        BindInteraction(Type, Width, Height);
    }

    private static int Act(int x, int y) => Main.tile[x, y].TileFrameX / (9 * 18);

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override void MouseOver(int i, int j)
    {
        int index = Act(i, j);
        ReedIdol.Prompt(!ForestVigil.Finished ? ForestPlayhouse.Line("Docked") :
            ForestPlayhouse.Playing == index ? ForestPlayhouse.Line("Stop") :
            Lang.GetItemNameValue(ForestMusicBox.ItemFor(index)));
    }

    public override bool RightClick(int i, int j)
    {
        ForestPlayhouse.Listen(Act(i, j));
        return true;
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (ForestPlayhouse.Playing == Act(i, j))
            tileFrameY += (short)(Main.GameUpdateCount / 8 % 8 * (11 * 18));
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        int index = Act(i, j);
        if (ForestVigil.Finished && j == Floor - 7 && i == ForestPlayhouse.Panel(index))
            (r, g, b) = ForestPlayhouse.Playing == index ? (1.47f, 1.25f, 1.1f) : (.85f, .63f, .55f);
    }
}
