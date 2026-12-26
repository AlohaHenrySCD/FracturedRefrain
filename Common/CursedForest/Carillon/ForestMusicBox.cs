using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.CursedForest;

public abstract class ForestMusicBox(int index) : ModItem
{
    internal const int Count = 6;
    internal const string Art = "FracturedRefrain/Common/CursedForest/Carillon/";
    private const string Folder = "FracturedRefrain/Common/CursedForest/Music/";

    // Each index is also the placement style saved in the world.
    private static (int ItemType, string Path) Track(int index) => index switch
    {
        0 => (ModContent.ItemType<LanternsMusicBox>(), Folder + "Lanterns"),
        1 => (ModContent.ItemType<SkyloomMusicBox>(), Folder + "Skyloom"),
        2 => (ModContent.ItemType<AntlersMusicBox>(), Folder + "Antlers"),
        3 => (ModContent.ItemType<BranchboundMusicBox>(), Folder + "Branchbound"),
        4 => (ModContent.ItemType<LastKnotMusicBox>(), Folder + "LastKnot"),
        5 => (ModContent.ItemType<SeventeenMusicBox>(), Folder + "Seventeen"),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    internal static int ItemFor(int index) => Track(index).ItemType;
    internal static int MusicFor(int index) => Main.dedServ ? 0 : MusicLoader.GetMusicSlot(Track(index).Path);

    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestCarillon.Items";
    public override void SetDefaults() => Item.DefaultToMusicBox(ModContent.TileType<ForestMusicBoxTile>(), index);

    public override void SetStaticDefaults()
    {
        ItemID.Sets.CanGetPrefixes[Type] = false;
        ItemID.Sets.ShimmerTransformToItem[Type] = ItemID.MusicBox;
        // The server uses slot zero and still needs the tile rows for WorldGen.SwitchMB.
        MusicLoader.AddMusicBox(Mod, MusicFor(index), Type, Item.createTile, index * ForestMusicBoxTile.Stride);
    }
}

public sealed class LanternsMusicBox() : ForestMusicBox(0);
public sealed class SkyloomMusicBox() : ForestMusicBox(1);
public sealed class AntlersMusicBox() : ForestMusicBox(2);
public sealed class BranchboundMusicBox() : ForestMusicBox(3);
public sealed class LastKnotMusicBox() : ForestMusicBox(4);
public sealed class SeventeenMusicBox() : ForestMusicBox(5);

public sealed class ForestMusicBoxTile : ModTile
{
    internal const int Stride = 36;
    private static readonly Color[] Tones = new Color[ForestMusicBox.Count]
    {
        new(255, 159, 80), new(94, 227, 215), new(255, 203, 122),
        new(199, 124, 255), new(255, 89, 120), new(132, 251, 212)
    };

    public override string Texture => ForestMusicBox.Art + Name;

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileObsidianKill[Type] = Main.tileLighted[Type] = true;
        TileID.Sets.HasOutlines[Type] = TileID.Sets.DisableSmartCursor[Type] = true;
        DustType = DustID.WoodFurniture;

        TileObjectData.newTile.CopyFrom(TileObjectData.Style2x2);
        TileObjectData.newTile.LavaDeath = false;
        // X = 0 and 36 are the same placement style, so either state drops the correct box.
        TileObjectData.newTile.StyleLineSkip = 2;
        TileObjectData.addTile(Type);

        for (int index = 0; index < Tones.Length; index++)
            AddMapEntry(Tones[index], ItemLoader.GetItem(ForestMusicBox.ItemFor(index)).DisplayName);
    }

    public override ushort GetMapOption(int i, int j) => (ushort)(Main.tile[i, j].TileFrameY / Stride);
    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override void MouseOver(int i, int j)
    {
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = ForestMusicBox.ItemFor(GetMapOption(i, j));
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        // Animate only the draw coordinates. SceneMetrics looks for frame X exactly 36.
        if (tileFrameX >= Stride)
            tileFrameX += (short)(Main.GameUpdateCount / 8 % 8 * Stride);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile tile = Main.tile[i, j];
        if (!tile.HasUnactuatedTile || tile.TileFrameX < Stride || tile.TileFrameY % Stride != 0)
            return;
        Vector3 light = Tones[tile.TileFrameY / Stride].ToVector3() * .65f;
        (r, g, b) = (light.X, light.Y, light.Z);
    }
}
