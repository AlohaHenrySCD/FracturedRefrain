using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using FracturedRefrain.Common.CursedForest.Landscape;
using static FracturedRefrain.Common.CursedForest.ForestMap;
using static FracturedRefrain.Common.CursedForest.ForestVigil;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void BuildVigil()
    {
        Clear(Landing - 17, Landing + 17, Floor - 31, Floor);
        Platform(Landing - 17, Landing + 17, ForestVigil.Deck);
        Prop<BoatHouse>(Landing, ForestVigil.Deck);
        for (int i = 0; i < 3; i++)
        {
            int x = Stand(i).ToTileCoordinates().X;
            Clear(x - 1, x + 1, ForestVigil.Deck - 4, ForestVigil.Deck);
            Prop<RiverDrum>(x, ForestVigil.Deck, i);
        }
        for (int i = 0; i < 5; i++)
        {
            int x = Landing - 16 + i * 8;
            Pillar(x, ForestVigil.Deck + 1, Surface(x));
        }
        foreach (int x in new[] { ShorePost, VillagePost })
        {
            int floor = Surface(x);
            Clear(x - 3, x + 3, floor - 9, floor);
            Prop<FerryBell>(x, floor);
        }
        // Two different figureheads meet on the same line over the square.
        Prop<LanternWatch>(Village - 23, Floor - 19);
        Prop<LanternWatch>(Village + 22, Floor - 19, 1);
        Prop<ForestPole>(Village - 20, Floor - 18);
        Prop<ForestPole>(Village + 19, Floor - 18, 3);
        Prop<PaperLantern>(Village, Floor - 21);
    }
}

public sealed class BoatHouse() : ForestFixture(35, 29, true)
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestVigil.Tiles";
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (ForestWorld.Fighting)
            return;
        if (i == Landing && j == Deck - 23)
            (r, g, b) = (.43f, .84f, .86f);
        if (System.Math.Abs(i - Landing) == 13 && j == Deck - 9)
            (r, g, b) = (.9f, .45f, .18f);
    }
}

public sealed class LanternWatch() : ForestFixture(11, 27)
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestVigil.Tiles";
}

public sealed class PaperLantern() : ForestFixture(34, 15, true)
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestVigil.Tiles";
    private static int Index(int x) => (x - (Village - 17)) / 2;
    internal static int Row(int index) => Floor - 30 + (index * (16 - index) + 8) / 11;
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (ForestHomecoming.Lit(Index(i)))
            tileFrameY += (short)(Height * 18);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        int index = Index(i);
        if (i % 2 == 0 && j == Row(index) && ForestHomecoming.Lit(index))
            (r, g, b) = ForestWorld.Slain ? (1.15f, .68f, .33f) : (1.26f, .55f, .23f);
    }
}

public sealed class RiverDrum() : ForestFixture(3, 4, true)
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestVigil.Tiles";

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        BindInteraction(Type, Width, Height);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => ForestWorld.Resolved;
    private static int Hand(int i, int j) => Main.tile[i, j].TileFrameX / 54;
    public override void MouseOver(int i, int j) => ReedIdol.Prompt(Line(Finished ? "After" : ForestWorld.Resolved ? "Hand" + Hand(i, j) : "Cold"));
    public override bool RightClick(int i, int j)
    {
        if (!ForestWorld.Resolved || Finished)
            Main.NewText(Line(Finished ? "After" : "Cold"), Color.LightSkyBlue);
        else
            ForestJourney.Interact((byte)(120 + Hand(i, j)));
        return true;
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (Boat is { } conductor && conductor.Bright(tileFrameX / 54))
            tileFrameY += 4 * 18;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile part = Main.tile[i, j];
        if (ForestWorld.Fighting || part.TileFrameX % 54 != 18 || part.TileFrameY != 36)
            return;
        int hand = Hand(i, j);
        var light = Hue(hand).ToVector3() * (Boat?.Bright(hand) == true ? 1.5f : .6f);
        (r, g, b) = (light.X, light.Y, light.Z);
    }
}

public sealed class FerryBell() : ForestFixture(7, 9, true)
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestVigil.Tiles";
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        BindInteraction(Type, Width, Height);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => Finished;
    public override void MouseOver(int i, int j) => ReedIdol.Prompt(Line(Finished ? i > East ? "ToVillage" : "ToShore" : "Sleeping"));

    public override bool RightClick(int i, int j)
    {
        if (Finished)
            ForestJourney.Interact((byte)(i > East ? 123 : 124));
        else if (Main.netMode != NetmodeID.Server)
            Main.NewText(Line(ForestWorld.Resolved ? "Where" : "Sleeping"), Color.Gold);
        return true;
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (Finished)
            tileFrameX += 7 * 18;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Finished && i is VillagePost or ShorePost && j == Floor - 5)
            (r, g, b) = (.38f, 1f, .91f);
    }
}
