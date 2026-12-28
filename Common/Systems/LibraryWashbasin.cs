using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.ObjectData;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Common.Systems;

// Coordinates are relative to the centre of the ground floor, as in GrandLibraryBuilder.Hall.
public sealed class LibraryWashbasin : ModSystem
{
    internal const int Left = -12, Top = -12, Width = 5, Height = 2;
    private const int Right = Left + Width - 1;
    private const string CheckedKey = "LibraryWashbasinChecked";
    private const string FittedKey = "LibraryWashbasinFitted";
    private bool checkedLayout, fitted, occupied;
    private TagCompound invalidFlags;

    public override void ClearWorld()
    {
        checkedLayout = fitted = occupied = false;
        invalidFlags = null;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (invalidFlags != null)
        {
            foreach (var entry in invalidFlags)
                tag[entry.Key] = entry.Value;
            return;
        }
        if (LayoutUnavailable)
        {
            if (checkedLayout) tag[CheckedKey] = true;
            if (fitted) tag[FittedKey] = true;
            return;
        }
        if (!HasLibrary)
            return;

        // A transient occupant may leave before the next load. Preserve the previous
        // decision in this case, including a missing CheckedKey for pre-basin worlds.
        if (occupied && !HasCabinet(SurfaceBounds.Center.X, SurfaceBounds.Bottom - 1))
        {
            if (checkedLayout)
                tag[CheckedKey] = true;
            return;
        }

        tag[CheckedKey] = true;
        tag[FittedKey] = true;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ClearWorld();
        checkedLayout = ReadLibraryFlag(tag, CheckedKey, out object badCheck);
        fitted = ReadLibraryFlag(tag, FittedKey, out object badFit);
        // Both decisions are required before changing any furniture or liquid.
        if (badCheck != null || badFit != null)
            invalidFlags = tag;
    }

    public override void PostWorldLoad()
    {
        if (invalidFlags != null || fitted || !HasLibrary || Main.netMode == NetmodeID.MultiplayerClient ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;

        fitted = true;
        int x = SurfaceBounds.Center.X, y = SurfaceBounds.Bottom - 1;
        if (SurfaceBounds.Width != 65 || SurfaceBounds.Height != 37 ||
            VaultBounds != new Rectangle(x - 82, y + 14, 164, 184) ||
            !WorldGen.InWorld(x - 15, y - 20, 2) || !WorldGen.InWorld(x - 4, y - 10, 2))
            return;

        // A checked world may have had its sink deliberately removed. Only migrate
        // the intact old structure; never treat an empty bay as a new source of water.
        bool move = Main.tile[x - 10, y - 16].HasTile;
        if ((!move && checkedLayout) || !OriginalBay(x, y, move))
            return;

        Rectangle work = new((x + Left) * 16, (y + Top) * 16, Width * 16, Height * 16);
        Rectangle old = new((x - 10) * 16, (y - 16) * 16, 5 * 16, 3 * 16);
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (work.Intersects(npc.Hitbox) || (move && old.Intersects(npc.Hitbox)))
            {
                occupied = true;
                return;
            }
        }

        Place(x, y, move);
        for (int i = Left; i <= Right; i++)
        for (int j = Top; j < Top + Height; j++)
            if (Main.tile[x + i, y + j].HasTile)
                WorldGen.TileFrame(x + i, y + j);
    }

    private static bool Plain(Tile t) =>
        !t.HasActuator && !t.IsActuated && !t.RedWire && !t.BlueWire && !t.GreenWire && !t.YellowWire &&
        t.TileColor == PaintID.None && t.WallColor == PaintID.None &&
        !t.IsTileInvisible && !t.IsWallInvisible && !t.IsTileFullbright && !t.IsWallFullbright &&
        !t.IsHalfBlock && t.Slope == 0;

    private static bool OriginalWall(Tile t, int offset) =>
        t.WallType == (offset == -8 ? WallID.Planked : WallID.Wood);

    private static bool Is(Tile t, int type) => t.HasUnactuatedTile && t.TileType == type;
    private static bool Framed(Tile t, int type, int col, int row) =>
        Is(t, type) && t.TileFrameX == 18 * col && t.TileFrameY == 18 * row;

    private static bool WaterCell(Tile t, bool surface) =>
        (surface ? Is(t, TileID.Platforms) && t.TileFrameY == 0 : !t.HasTile) &&
        (t.LiquidAmount == 0 || t.LiquidType == LiquidID.Shimmer);

    // The cutaway may dress only the real cabinet, never a gap or a player's replacement.
    internal static bool HasCabinet(int x, int y)
    {
        for (int i = Left; i <= Right; i++)
        for (int j = Top; j <= Top + Height; j++)
        {
            Tile tile = Main.tile[x + i, y + j];
            if (!Plain(tile) || !OriginalWall(tile, i))
                return false;
            if (j == Top + Height || i == Left || i == Right)
            {
                if (!Is(tile, j == Top + Height ? TileID.WoodBlock : TileID.MarbleBlock))
                    return false;
            }
            else if (!WaterCell(tile, j == Top))
                return false;
        }
        return true;
    }

    private static bool OriginalBay(int x, int y, bool move)
    {
        if (!Is(Main.tile[x - 4, y - 16], TileID.Rope) ||
            !Is(Main.tile[x - 8, y - 20], TileID.WoodBlock))
            return false;

        int note = ModContent.TileType<WashbasinNoteTile>();
        for (int i = -15; i <= -6; i++)
        for (int j = i < -13 ? -14 : -19; j <= -10; j++)
        {
            Tile t = Main.tile[x + i, y + j];
            if (!Plain(t) || !OriginalWall(t, i) ||
                TileEntity.ByPosition.ContainsKey(new Point16(x + i, y + j)))
                return false;

            if (move && i is >= -9 and <= -7 && j is -16 or -15)
            {
                if (!WaterCell(t, j == -16))
                    return false;
                continue;
            }

            // Require the entire vanilla chair and table, both rows of the original
            // note and every block of the hanging tub. All other space must be clear.
            if (t.LiquidAmount != 0)
                return false;
            bool matches = (i, j) switch
            {
                (_, -10) => Is(t, TileID.WoodBlock),
                (-12, -12 or -11) => Framed(t, TileID.Chairs, 0, j + 12),
                (>= -11 and <= -9, -12 or -11) => Framed(t, TileID.Tables, i + 11, j + 12),
                (>= -13 and <= -11, -18 or -17) when move => Framed(t, note, i + 13, j + 18),
                (>= -10, >= -16 and <= -14) when move => Is(t, TileID.MarbleBlock),
                _ => !t.HasTile
            };
            if (!matches)
                return false;
        }
        return true;
    }

    internal static void Place(int x, int y, bool move = false)
    {
        // Leave the wooden floor intact as the bottom. The top row of platforms
        // sits in the liquid so residents can cross without touching the Shimmer.
        for (int i = Left; i <= Right; i++)
        for (int j = Top; j < Top + Height; j++)
        {
            Tile t = Main.tile[x + i, y + j];
            if (i == Left || i == Right)
            {
                t.ResetToType(TileID.MarbleBlock);
                continue;
            }

            if (j == Top)
                t.ResetToType(TileID.Platforms);
            else
                t.ClearTile();
            t.LiquidAmount = move ? Main.tile[x + i + 2, y + j - 4].LiquidAmount : byte.MaxValue;
            t.LiquidType = t.LiquidAmount == 0 ? LiquidID.Water : LiquidID.Shimmer;
        }

        ushort note = (ushort)ModContent.TileType<WashbasinNoteTile>();
        for (int i = 0; i < 3; i++)
        for (int j = 0; j < 2; j++)
        {
            Tile tile = Main.tile[x - 15 + i, y - 14 + j];
            tile.ResetToType(note);
            tile.TileFrameX = (short)(18 * i);
            tile.TileFrameY = (short)(18 * j);
            if (move)
                Main.tile[x - 13 + i, y - 18 + j].ClearTile();
        }

        if (!move)
            return;
        for (int i = -10; i <= -6; i++)
        for (int j = -16; j <= -14; j++)
        {
            Tile old = Main.tile[x + i, y + j];
            old.ClearTile();
            old.LiquidAmount = 0;
            old.LiquidType = LiquidID.Water;
        }
    }
}

public sealed class WashbasinNoteTile : ModTile
{
    private const string Key = "Mods.FracturedRefrain.Washbasin.";
    public override string Texture => "FracturedRefrain/Content/Tiles/SketchPinboardTile";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileNoAttach[Type] = true;
        TileID.Sets.FramesOnKillWall[Type] = true;
        AddMapEntry(new Color(201, 103, 103), Language.GetText(Key + "MapEntry"));
        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style3x2);
        data.AnchorBottom = AnchorData.Empty;
        data.AnchorWall = true;
        TileObjectData.addTile(Type);
    }

    public override void MouseOver(int i, int j)
    {
        Main.LocalPlayer.noThrow = 2;
        Main.LocalPlayer.cursorItemIconEnabled = true;
        Main.LocalPlayer.cursorItemIconID = ItemID.Book;
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Main.NewText(Language.GetTextValue(Key + "Note"), Color.Wheat);
        return true;
    }
}
