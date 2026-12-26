using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.CursedForest;

public sealed class MothBloom() : ForestFixture(3, 3, true)
{
    public override string Texture => ForestGarden.Art + Name;
    public override string LocalizationCategory => "ForestGarden.Tiles";

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        TileID.Sets.HasOutlines[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x3);
        TileObjectData.newTile.CoordinateHeights = [16, 16, 16];
        TileObjectData.newTile.StyleHorizontal = true;
        TileObjectData.addTile(Type);
    }

    private static int Index(int i, int j) => Main.tile[i, j].TileFrameX / 54;
    private static bool Available(int i, int j) => ForestStory.Exploring &&
        (ForestGarden.Done || Index(i, j) == 0 && !ForestGarden.Playing);
    private static bool CanRead => ForestGarden.Done && Main.LocalPlayer.HasItem(ModContent.ItemType<PaperFox>());

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => Available(i, j);

    public override void MouseOver(int i, int j)
    {
        if (!Available(i, j))
            return;
        Player p = Main.LocalPlayer;
        p.noThrow = 2;
        p.cursorItemIconEnabled = true;
        p.cursorItemIconID = -1;
        p.cursorItemIconText = ForestGarden.Text(CanRead ? "Read" : ForestGarden.Done ? "Take" : "Play");
    }

    public override bool RightClick(int i, int j)
    {
        if (!Available(i, j) || Main.netMode == NetmodeID.Server)
            return false;
        if (CanRead)
            JourneyCard.Show(ForestGarden.Text("Back"), ForestGarden.Text("Note"), Color.Pink);
        else
            ForestJourney.Interact((byte)(100 + Index(i, j)));
        return true;
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY) =>
        tileFrameY += (short)(54 * ForestGarden.FlowerFrame(Index(i, j)));

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile part = Main.tile[i, j];
        if (part.IsActuated || part.TileFrameX % 54 != 18 || part.TileFrameY != 18)
            return;
        (r, g, b) = ForestGarden.FlowerFrame(Index(i, j)) switch
        {
            1 => (.42f, 1.38f, 1.15f),
            2 => (1.45f, 1.07f, .33f),
            3 => (1.40f, .32f, .46f),
            4 => (1.15f, .64f, 1.08f),
            _ => (.43f, .27f, .57f)
        };
    }
}
