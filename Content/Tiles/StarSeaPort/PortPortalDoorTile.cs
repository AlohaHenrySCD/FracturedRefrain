using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Tiles.StarSeaPort;

public sealed class PortPortalDoorTile : PortTile
{
    public override void SetStaticDefaults()
    {
        Furniture(new Color(186, 132, 66));
        Fixture(3, 4, FixtureMount.Wall);
    }

    private static Point Origin(int i, int j)
    {
        Tile tile = Main.tile[i, j];
        return new Point(i - tile.TileFrameX / 18, j - tile.TileFrameY / 18);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) =>
        FirmamentPort.Active || PortRegistry.Partner(Origin(i, j), out _);

    public override void MouseOver(int i, int j)
    {
        if (!FirmamentPort.Active && !PortRegistry.Partner(Origin(i, j), out _))
            return;
        Main.LocalPlayer.noThrow = 2;
        Main.LocalPlayer.cursorItemIconEnabled = true;
        Main.LocalPlayer.cursorItemIconID = ModContent.ItemType<PortPortalDoor>();
    }

    public override bool RightClick(int i, int j) =>
        Main.netMode != NetmodeID.Server && PortPassage.Use(Origin(i, j));

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        tileFrameX += (short)(54 * PortPassage.Frame(Origin(i, j)));
    }

    public override void DrawEffects(int i, int j, SpriteBatch spriteBatch, ref TileDrawInfo drawData)
    {
        if (drawData.tileFrameX >= 54)
            drawData.finalColor = Color.Lerp(drawData.finalColor, Color.White, drawData.tileFrameX / 54 * 0.23f);
    }
}
