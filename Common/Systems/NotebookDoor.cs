using FracturedRefrain.Content.Items.Placeable;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Systems;

public abstract class NotebookDoor : NotebookFurniture
{
    protected void DoorData(bool open)
    {
        TileID.Sets.HasOutlines[Type] = true;
        AddToArray(ref TileID.Sets.RoomNeeds.CountsAsDoor);
        AddMapEntry(new Color(214, 203, 178), CreateMapEntryName());

        // OpenDoor uses two mirrored halves. CloseDoor picks one of three columns per row.
        TileObjectData data = TileObjectData.newTile;
        data.Width = open ? 2 : 1;
        data.Height = 3;
        data.Origin = new Point16(0, 0);
        data.CoordinateHeights = [16, 16, 16];
        data.CoordinateWidth = 16;
        data.CoordinatePadding = 2;
        data.UsesCustomCanPlace = data.StyleHorizontal = true;
        data.StyleMultiplier = data.StyleWrapLimit = open ? 2 : 3;
        data.LavaDeath = false;
        data.Direction = open ? TileObjectDirection.PlaceRight : TileObjectDirection.None;
        data.AnchorTop = data.AnchorBottom = new AnchorData(AnchorType.SolidTile, 1, 0);
        for (int hinge = 0; hinge < data.Width; hinge++)
            for (int row = hinge == 0 ? 1 : 0; row < 3; row++)
            {
                TileObjectData alternate = TileObjectData.newAlternate;
                alternate.CopyFrom(data);
                alternate.Origin = new Point16(hinge, row);
                if (hinge == 1)
                {
                    alternate.Direction = TileObjectDirection.PlaceLeft;
                    alternate.AnchorTop = alternate.AnchorBottom = new AnchorData(AnchorType.SolidTile, 1, 1);
                }
                TileObjectData.addAlternate(hinge);
            }
        TileObjectData.addTile(Type);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => true;

    public override void MouseOver(int i, int j)
    {
        Main.LocalPlayer.noThrow = 2;
        Main.LocalPlayer.cursorItemIconEnabled = true;
        Main.LocalPlayer.cursorItemIconID = ModContent.ItemType<SketchDoor>();
    }
}
