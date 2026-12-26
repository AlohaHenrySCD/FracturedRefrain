using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public abstract class CrownFixture(int width, int height, bool light = false) : ForestFixture(width, height, light)
{
    public override string Texture => "FracturedRefrain/Common/CursedForest/Crown/" + Name;
    public override string LocalizationCategory => "ForestCrown.Tiles";
}

public abstract class CrownControl(int width, int height) : CrownFixture(width, height, true)
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        BindInteraction(Type, Width, Height);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => ForestStory.Exploring;
    protected abstract string Caption(Tile part);
    protected abstract void Use(Tile part);

    public override void MouseOver(int i, int j)
    {
        if (!ForestStory.Exploring)
            return;
        Player p = Main.LocalPlayer;
        p.noThrow = 2;
        p.cursorItemIconEnabled = true;
        p.cursorItemIconID = -1;
        p.cursorItemIconText = Caption(Main.tile[i, j]);
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server || !ForestStory.Exploring)
            return false;
        Use(Main.tile[i, j]);
        return true;
    }
}

public sealed class WindKnot() : CrownControl(5, 5)
{
    internal static Knot Style(Tile part) => (Knot)(part.TileFrameX / 90);

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings)
    {
        Knot knot = Style(Main.tile[i, j]);
        return ForestStory.Exploring && (ForestCrown.Available(knot) || knot == Knot.Wheel && ForestCrown.Finished);
    }

    protected override string Caption(Tile part)
    {
        Knot knot = Style(part);
        if (!ForestCrown.Available(knot))
            return ForestCrown.Text(knot == Knot.Wheel && ForestCrown.Finished ? "ReadLetter" : "Inspect");
        return ForestCrown.Text(knot == Knot.Wheel && ForestWorld.Resolved ? "Restart" : knot.ToString());
    }

    protected override void Use(Tile part)
    {
        Knot knot = Style(part);
        if (knot == Knot.Wheel && ForestCrown.Finished)
            ForestCrown.ReadLetter();
        else if (ForestCrown.Available(knot))
            ForestJourney.Interact((byte)(ForestCrown.FirstAction + (byte)knot));
        else
            Main.NewText(ForestCrown.Hint, Color.PaleTurquoise);
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY) =>
        tileFrameY += (short)(ForestCrown.Frame(Style(Main.tile[i, j])) * 90);

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile part = Main.tile[i, j];
        if (!part.HasUnactuatedTile || part.TileFrameX % 90 != 36 || part.TileFrameY != 36)
            return;
        Knot knot = Style(part);
        bool solved = knot is Knot.Left or Knot.Middle or Knot.Right &&
            ForestCrown.Frame(knot) == (int)knot - (int)Knot.Left;
        (r, g, b) = solved || ForestCrown.Finished ? (.50f, 1.25f, 1.08f) :
            ForestCrown.Available(knot) ? (1.26f, .92f, .54f) : (.71f, .50f, .62f);
    }
}

public sealed class WeaverLedger() : CrownControl(3, 3)
{
    protected override string Caption(Tile part) => ForestCrown.Text(ForestCrown.Finished ? "ReadLetter" : "Note");
    protected override void Use(Tile part) => Main.NewText(ForestCrown.ReadNote(), Color.Wheat);
}

// Wind vanes and cloth move by swapping native tile frames, including while the
// observer is at the other end of a section. The assembly shares one clock.
public sealed class CrownSail() : CrownFixture(13, 13, true)
{
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (!ForestWorld.Fighting && (i < 774 ? ForestCrown.Blowing : ForestCrown.Finished))
            tileFrameY += (short)(Main.GameUpdateCount / 6 % 8 * 234);
    }
}

public sealed class BreezeVent() : CrownFixture(5, 2, true)
{
    internal static bool On(int x) => x < 600 ? ForestCrown.Blowing : ForestCrown.Woven;
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (!ForestWorld.Fighting && On(i))
            tileFrameY += (short)((1 + Main.GameUpdateCount / 7 % 4) * 36);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile t = Main.tile[i, j];
        if (On(i) && t.HasUnactuatedTile && t.TileFrameX % 90 == 36 && t.TileFrameY == 0)
            (r, g, b) = (.52f, 1.26f, 1.24f);
    }
}

public sealed class SwallowPennant() : CrownFixture(7, 5)
{
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (!ForestWorld.Fighting)
            tileFrameY += (short)(Main.GameUpdateCount / 8 % 6 * 90);
    }
}

public sealed class ThreadBanner() : CrownFixture(3, 4, true);
public sealed class WindCar() : CrownFixture(13, 8);
public sealed class WeaverTapestry() : CrownFixture(5, 9);
public sealed class ShuttleLine() : CrownFixture(1, 1);
public sealed class SpringLock() : CrownFixture(11, 4, true);
