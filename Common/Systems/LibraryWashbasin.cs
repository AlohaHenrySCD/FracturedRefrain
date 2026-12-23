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

// The liquid itself is saved and synchronized by Terraria. Only the one-time
// installation check belongs to this system, never a "full" flag.
public sealed class LibraryWashbasin : ModSystem
{
    private const string CheckedKey = "LibraryWashbasinChecked";
    private bool checkedLayout;

    public override void ClearWorld() => checkedLayout = false;

    public override void SaveWorldData(TagCompound tag)
    {
        if (HasLibrary)
            tag[CheckedKey] = true;
    }

    public override void LoadWorldData(TagCompound tag) => checkedLayout = tag.GetBool(CheckedKey);

    public override void PostWorldLoad()
    {
        if (checkedLayout || !HasLibrary || Main.netMode == NetmodeID.MultiplayerClient ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;
        checkedLayout = true;

        int x = SurfaceBounds.Center.X, y = SurfaceBounds.Bottom - 1;
        if (!OriginalBay(x, y))
            return;

        Place(x, y);
        // Do not reframe walls or neighbouring furniture in an existing save.
        for (int i = x - 10; i <= x - 6; i++)
        for (int j = y - 16; j <= y - 14; j++)
            WorldGen.TileFrame(i, j);
    }

    private static bool OriginalBay(int x, int y)
    {
        if (SurfaceBounds.Width != 65 || SurfaceBounds.Height != 37 ||
            VaultBounds != new Rectangle(x - 82, y + 14, 164, 184) ||
            !WorldGen.InWorld(x - 13, y - 20, 2) || !WorldGen.InWorld(x - 4, y - 10, 2))
            return false;

        static bool Is(int i, int j, int type) =>
            Main.tile[i, j].HasUnactuatedTile && Main.tile[i, j].TileType == type;

        // Check both neighbouring fixtures and the full clearance above/below the sink.
        if (!Is(x - 10, y - 11, TileID.Tables) || !Is(x - 4, y - 16, TileID.Rope) ||
            !Is(x - 8, y - 20, TileID.WoodBlock) || !Is(x - 8, y - 10, TileID.WoodBlock))
            return false;

        for (int i = x - 13; i <= x - 6; i++)
        for (int j = y - 19; j <= y - 13; j++)
        {
            Tile t = Main.tile[i, j];
            if (t.HasTile || t.WallType != (i == x - 8 ? WallID.Planked : WallID.Wood) ||
                t.LiquidAmount != 0 || t.HasActuator || t.IsActuated || t.RedWire || t.BlueWire ||
                t.GreenWire || t.YellowWire || t.TileColor != PaintID.None || t.WallColor != PaintID.None ||
                t.IsTileInvisible || t.IsWallInvisible || t.IsTileFullbright || t.IsWallFullbright ||
                t.IsHalfBlock || t.Slope != 0 || TileEntity.ByPosition.ContainsKey(new Point16(i, j)))
                return false;
        }

        Rectangle basin = new((x - 10) * 16, (y - 16) * 16, 5 * 16, 3 * 16);
        foreach (NPC npc in Main.ActiveNPCs)
            if (basin.Intersects(npc.Hitbox))
                return false;
        return true;
    }

    // The walkway sits *in* the surface row. Its top is flush with the rim,
    // leaving three tiles of headroom and a clear line to the water.
    internal static void Place(int x, int y)
    {
        for (int i = x - 10; i <= x - 6; i++)
        for (int j = y - 16; j <= y - 14; j++)
        {
            Tile tile = Main.tile[i, j];
            if (i == x - 10 || i == x - 6 || j == y - 14)
                tile.ResetToType(TileID.MarbleBlock);
            else
            {
                if (j == y - 16)
                    tile.ResetToType(TileID.Platforms);
                tile.LiquidType = LiquidID.Shimmer;
                tile.LiquidAmount = byte.MaxValue;
            }
        }

        ushort note = (ushort)ModContent.TileType<WashbasinNoteTile>();
        for (int i = 0; i < 3; i++)
        for (int j = 0; j < 2; j++)
        {
            Tile tile = Main.tile[x - 13 + i, y - 18 + j];
            tile.ResetToType(note);
            tile.TileFrameX = (short)(18 * i);
            tile.TileFrameY = (short)(18 * j);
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
