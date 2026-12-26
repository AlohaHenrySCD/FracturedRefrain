using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;
using static FracturedRefrain.Common.CursedForest.ForestFerry;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void BuildFerry()
    {
        // A deep pool under the four jetties. Every animal and its reflection
        // occupies real, separately lit tiles on opposite sides of the water.
        Clear(1079, 1157, 423, Floor);
        for (int x = 1081; x < 1156; x++)
            for (int y = Floor; y < Surface(x); y++)
                Wall(x, y, WallOf<ForestMud>());

        Platform(1078, 1158, Floor - 1);
        for (int i = 0; i < 4; ++i)
        {
            int x = Dock(i);
            for (int side = 0; side < 2; side++)
            {
                int top = side == 0 ? Floor - 7 : Floor;
                for (int u = 0; u < 5; u++)
                    for (int v = 0; v < 6; v++)
                    {
                        Tile tile = Block(x - 2 + u, top + v, TileOf<ReedIdol>());
                        tile.TileFrameX = (short)((i * 5 + u) * 18);
                        tile.TileFrameY = (short)((side * 6 + v) * 18);
                    }
            }
            foreach (int dx in new[] { -3, 3 })
            {
                Pillar(x + dx, Floor, Surface(x + dx));
                Prop<ForestLily>(x + dx + System.Math.Sign(dx), Floor + 2, i % 2);
            }
        }
        for (int i = 0; i < 5; i++)
        {
            int x = 1086 + i * 16;
            Step(x, 445);
            Step(x + 3, 441);
            if (i % 2 == 0)
            {
                Step(x - 2, 437);
                Prop<ForestLantern>(x - 2, 437, i % 3);
            }
            Prop<ForestReed>(x, Floor + 2, i % 2);
        }
        foreach (int x in new[] { 1080, 1156 })
        {
            Post(x, Floor, 7);
            Prop<ForestHearth>(x + (x == 1080 ? -3 : 3), Floor);
        }

        // The shutter belongs to the lock. The hoist stays put when it opens.
        Clear(GateX - 8, GateX + 8, 418, Floor);
        Prop<LockHouse>(GateX, Floor);
        for (int x = GateX - 2; x <= GateX + 2; ++x)
            for (int y = Floor - 18; y < Floor; ++y)
            {
                Tile shutter = Block(x, y, TileOf<Sluice>());
                shutter.TileFrameX = (short)((x - GateX + 2) * 18);
                shutter.TileFrameY = (short)((y - Floor + 18) * 18);
            }
        // Climb to the swamp chime from the ferry side of the lock.
        for (int n = 0; n < 5; n++)
            Step(1079 - n * 4 - (n == 3 ? 1 : 0), 446 - n * 4);
    }

    internal static void ApplyFerry()
    {
        bool open = ForestJourney.Reached(ForestBeat.Ferry);
        for (int x = GateX - 2; x <= GateX + 2; ++x)
            for (int y = Floor - 18; y < Floor; ++y)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile && t.TileType == TileOf<Sluice>())
                    t.IsActuated = t.IsTileInvisible = open || ForestWorld.Fighting;
            }
        // Short gaps leave stepping stones. The last crossing restores the bridge.
        for (int x = 1081; x < 1156; x++)
        {
            Tile t = Main.tile[x, Floor - 1];
            if (t.HasTile && t.TileType == Deck)
            {
                bool gap = !open && System.Math.Abs(x - 1086) % 16 is <= 3 or >= 13;
                t.IsActuated = ForestWorld.Fighting || gap;
                t.IsTileInvisible = gap;
            }
        }
    }
}

public sealed class LockHouse() : ForestFixture(17, 32, true)
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestFerry.Tiles";
    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        int frame = ForestJourney.Reached(ForestBeat.Ferry) ? 6 :
            Vessel is { Leaving: true } ? (int)(Main.GameUpdateCount / 5 % 6) : 0;
        tileFrameX += (short)(frame * 17 * 18);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (ForestWorld.Fighting)
            return;
        if (i == GateX && j == Floor - 22)
            (r, g, b) = ForestJourney.Reached(ForestBeat.Ferry) ? (.3f, 1f, .85f) : (.9f, .35f, .22f);
        else if (System.Math.Abs(i - GateX) == 6 && j == Floor - 11)
            (r, g, b) = (.78f, .37f, .15f);
    }
}

public sealed class Sluice : ModTile
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestFerry.Tiles";
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileSolid[Type] = Main.tileBlockLight[Type] = true;
        AddMapEntry(new Color(119, 64, 55), CreateMapEntryName());
    }
    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak) => false;
    public override void MouseOver(int i, int j) => ReedIdol.Prompt(Text("Gate"));
}

public sealed class ReedIdol : ModTile
{
    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestFerry.Tiles";
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = Main.tileLighted[Type] = true;
        ForestFixture.BindInteraction(Type, 5, 6);
        AddMapEntry(new Color(137, 217, 176), CreateMapEntryName());
    }
    public override bool TileFrame(int i, int j, ref bool resetFrame, ref bool noBreak) => false;

    private static int Index(int i, int j) => Main.tile[i, j].TileFrameX / 90;

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (tileFrameY >= 108 && Vessel is { } boat)
            tileFrameX = (short)(tileFrameX % 90 + 90 * boat.Shadow(tileFrameX / 90));
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile part = Main.tile[i, j];
        if (part.TileFrameX % 90 != 36 || part.TileFrameY % 108 != 54 || part.IsActuated)
            return;
        int index = Index(i, j);
        if (j >= Floor && Vessel is { } boat)
            index = boat.Shadow(index);
        Vector3 light = Ink(index).ToVector3() * (j < Floor ? 1.1f : 1.38f);
        (r, g, b) = (light.X, light.Y, light.Z);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) =>
        Vessel?.Choosing == true;
    internal static void Prompt(string line)
    {
        Player p = Main.LocalPlayer;
        p.noThrow = 2;
        p.cursorItemIconEnabled = true;
        p.cursorItemIconID = -1;
        p.cursorItemIconText = line;
    }

    public override void MouseOver(int i, int j)
    {
        int index = Index(i, j);
        ForestFerry boat = Vessel;
        if (boat != null && j >= Floor)
            index = boat.Shadow(index);
        Prompt(Text("Animal" + index) + (boat?.Choosing == true ? " · " + Text("Pick") : ""));
    }

    public override bool RightClick(int i, int j)
    {
        if (Vessel?.Choosing == true)
            ForestJourney.Interact((byte)Index(i, j));
        else if (Main.netMode != NetmodeID.Server)
            Main.NewText(Hint, Ink(Index(i, j)));
        return true;
    }
}
