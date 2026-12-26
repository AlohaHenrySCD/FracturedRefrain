using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    // The two old watch posts give way to a low causeway. The existing pond,
    // its lilies and submerged bridge piers stay below the jumping course.
    internal static void BuildStag()
    {
        const int road = ForestStag.Road;
        for (int x = 886; x <= 1016; x++)
        {
            int top = x is 886 or 1016 ? road + 1 : road;
            Clear(x, x, 418, top);
            if (x is >= 922 and <= 948)
                continue;
            for (int j = top; j < ForestMap.Floor; j++)
            {
                Tile cell = Block(x, j, j == top ? TileOf<ForestDuff>() : TileOf<ForestLoam>());
                cell.Slope = SlopeType.Solid;
            }
        }
        Platform(922, 948, road);
        Bridge(921, 949, road);

        // Each rise is within a plain jump. A player can drop through either
        // bait ledge when the stag locks onto the mark.
        foreach ((int center, int y, int span) in new[]
        {
            (919, 444, 3), (930, 440, 5), (942, 436, 4), (953, 432, 4),
            (968, 432, 7), (983, 436, 4), (994, 432, 4), (1003, 436, 3),
            (1009, 440, 3), (1013, 444, 2), (958, 444, 4), (971, 440, 4),
            (984, 444, 3)
        })
        {
            Platform(center - span, center + span, y);
            foreach (int side in new[] { -1, 1 })
            {
                int edge = center + side * span;
                Prop<ForestBracket>(edge - side, y + 4, side > 0 ? 1 : 0);
                if (y >= 440 && (edge < 922 || edge > 948))
                {
                    if (y == 440)
                        Pillar(edge, y + 4, road);
                    continue;
                }
                int anchor = y - 1;
                while (anchor > 380 && !Main.tile[edge, anchor].HasTile)
                    anchor--;
                // A peg in the wood behind the platform can carry the rope
                // in the few columns where the canopy has an opening.
                if (anchor == 380 || anchor < 405)
                    anchor = 416 + edge % 3;
                for (int j = anchor + 1; j < y; j++)
                    Prop<ForestStay>(edge, j + 1);
                if (anchor <= 418)
                    Prop<StagPeg>(edge, anchor + 1);
            }
            if (span >= 4)
                Prop<StagPennant>(center, y + 4, (center + 1) % 3);
        }

        for (int k = 0; k < ForestStag.Lamps.Length; k++)
        {
            Point site = ForestStag.Lamps[k];
            for (int x = 0; x < 3; x++)
                for (int y = 0; y < 4; y++)
                {
                    Tile t = Block(site.X - 1 + x, site.Y - 4 + y, TileOf<StagBeacon>());
                    t.TileFrameX = (short)((k * 3 + x) * 18);
                    t.TileFrameY = (short)(y * 18);
                }
        }

        // The arch spans thirteen columns. Only the three woven trunks in
        // its throat collide. Both halves share the same authored frame grid.
        for (int x = 888; x <= 900; x++)
            for (int y = 422; y < road; y++)
            {
                Tile t = Block(x, y, TileOf<StagBower>());
                t.TileFrameX = (short)((x - 888) * 18);
                t.TileFrameY = (short)((y - 422) * 18);
            }

        Prop<StagCarving>(930, 440);
        Prop<StagCarving>(968, 432, 1);
        Prop<StagCarving>(983, 436, 2);
        Prop<StagCarving>(906, road, 2);
        Prop<ForestSnag>(964, road, 1);
        Prop<ForestSnag>(990, road);
        foreach (int x in new[] { 902, 915, 919, 952, 957, 968, 974, 983, 995, 1006, 1013 })
            Prop<ForestFern>(x, road, x % 4);
        foreach (int x in new[] { 925, 944, 951, 973, 993, 1005 })
        {
            int top = 418;
            while (top > 380 && !Main.tile[x, top - 1].HasTile)
                top--;
            if (top > 380)
                Pendant(x, top, 421 + x % 6 - top, x % 3);
        }
    }

    internal static void ApplyStag()
    {
        bool pass = ForestJourney.Reached(ForestBeat.Stag);
        int panel = !pass ? 0 : ForestJourney.Reached(ForestBeat.StagSaved) ? 1 : 2;
        ushort art = TileOf<StagBower>(), thorn = TileOf<StagThorn>();
        for (int x = 888; x <= 900; x++)
            for (int y = 422; y < ForestStag.Road; y++)
            {
                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType != art && t.TileType != thorn)
                    continue; // Section has not arrived yet.
                t.TileType = !pass && x is >= 893 and <= 895 ? thorn : art;
                t.TileFrameX = (short)((x - 888 + 13 * panel) * 18);
                t.IsActuated = ForestWorld.Fighting;
            }
    }
}

public class StagBower : ForestFixture
{
    public StagBower() : base(13, 26, true) { }
    public override string Texture => ForestStag.Art + nameof(StagBower);
    public override string LocalizationCategory => "ForestStag.Tiles";

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (ForestWorld.Fighting || i != 894 || j is not (426 or 434 or 443))
            return;
        (r, g, b) = !ForestJourney.Reached(ForestBeat.Stag) ? (.94f, .35f, 1.15f) :
            ForestJourney.Reached(ForestBeat.StagSaved) ? (.49f, 1.24f, 1.10f) : (.9f, .5f, .23f);
    }
}

public sealed class StagThorn : StagBower
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileSolid[Type] = true;
    }
}

public sealed class StagCarving() : ForestFixture(7, 6, true)
{
    public override string Texture => ForestStag.Art + Name;
    public override string LocalizationCategory => "ForestStag.Tiles";
}

public sealed class StagPeg() : ForestFixture(1, 1)
{
    public override string Texture => ForestStag.Art + Name;
    public override string LocalizationCategory => "ForestStag.Tiles";
}

public sealed class StagPennant() : ForestFixture(3, 3, true)
{
    public override string Texture => ForestStag.Art + Name;
    public override string LocalizationCategory => "ForestStag.Tiles";
}

public sealed class StagBeacon : ModTile
{
    public override string Texture => ForestStag.Art + Name;
    public override string LocalizationCategory => "ForestStag.Tiles";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileLighted[Type] = Main.tileNoAttach[Type] = true;
        TileID.Sets.HasOutlines[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x4);
        TileObjectData.addTile(Type);
        AddMapEntry(new Color(252, 196, 90), CreateMapEntryName());
    }

    private static int Index(int i, int j) => Main.tile[i, j].TileFrameX / 54;

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) =>
        ForestStory.Exploring && ForestJourney.Reached(ForestBeat.Ferry);

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        int light = ForestStag.Light(Index(i, j));
        tileFrameY += (short)(light * 72);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile t = Main.tile[i, j];
        if (t.IsActuated || t.TileFrameX % 54 != 18 || t.TileFrameY != 18)
            return;
        (r, g, b) = ForestStag.Light(Index(i, j)) switch
        {
            1 => (1.55f, 1.05f, .42f),
            2 => (.46f, 1.35f, 1.14f),
            _ => (.55f, .33f, .6f)
        };
    }

    public override void MouseOver(int i, int j)
    {
        if (!ForestStory.Exploring)
            return;
        var p = Main.LocalPlayer;
        p.noThrow = 2;
        p.cursorItemIconEnabled = true;
        p.cursorItemIconID = -1;
        p.cursorItemIconText = Language.GetTextValue(ForestStag.Key + (ForestStag.Light(Index(i, j)) == 1 ? "Kindle" : "Read"));
    }

    public override bool RightClick(int i, int j)
    {
        if (!ForestStory.Exploring || Main.netMode == NetmodeID.Server)
            return false;
        int index = Index(i, j);
        if (ForestJourney.Reached(ForestBeat.Stag))
            Main.NewText(Language.GetTextValue(ForestStag.Key + (ForestJourney.Reached(ForestBeat.StagSaved) ? "Rest" : "Empty")), Color.Gold);
        else
            ForestJourney.Interact((byte)(40 + index));
        return true;
    }
}
