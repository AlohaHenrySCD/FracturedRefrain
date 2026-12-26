using FracturedRefrain.Common.CursedForest.Landscape;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.ObjectInteractions;
using Terraria.ID;
using Terraria.Localization;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest.Prologue;

public sealed class ShoreMemory() : ForestFixture(5, 4, true)
{
    internal const int Trunk = Shore - 7, DeckY = Floor - 5, Oar = TunnelRight + 9;
    internal static Vector2 Child => Feet(Trunk, DeckY - 2);
    internal static Vector2 OarTip => Feet(Oar, Floor - 2);

    public override string LocalizationCategory => "ForestPrologue.Tiles";

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = Main.tileLighted[Type] = Main.tileNoAttach[Type] = true;
        BindInteraction(Type, Width, Height);
        AddMapEntry(new Color(251, 132, 84), CreateMapEntryName());
        AddMapEntry(new Color(224, 170, 96), Language.GetText(PaperLanding.Key + "Oar"));
    }

    public override ushort GetMapOption(int i, int j) => (ushort)(Main.tile[i, j].TileFrameX / 90);

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        int frame = (int)(Main.GameUpdateCount / 10 % 6);
        tileFrameY += (short)(((int)PaperLanding.Scarf * 6 + frame) * Height * 18);
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        Tile cell = Main.tile[i, j];
        if (ForestWorld.Fighting || cell.IsActuated || cell.TileFrameX % 90 != 36 || cell.TileFrameY != 18)
            return;
        bool ready = GetMapOption(i, j) == (int)PaperLanding.Scarf;
        (r, g, b) = ready ? (1.38f, .83f, .48f) : (.86f, .72f, .56f);
    }

    public override bool HasSmartInteract(int i, int j, SmartInteractScanSettings settings) => ForestStory.Exploring;

    public override void MouseOver(int i, int j)
    {
        if (!ForestStory.Exploring)
            return;
        Player player = Main.LocalPlayer;
        player.noThrow = 2;
        player.cursorItemIconEnabled = true;
        player.cursorItemIconID = -1;
        string action = (GetMapOption(i, j), PaperLanding.Scarf) switch
        {
            (0, ScarfPlace.Trunk) => "Take",
            (0, ScarfPlace.Oar) => "Turn",
            (0, _) => "Listen",
            (1, ScarfPlace.Bird) => "Tie",
            (1, ScarfPlace.Oar) => "Read",
            _ => "Inspect"
        };
        player.cursorItemIconText = Language.GetTextValue(PaperLanding.Key + action);
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server || !ForestStory.Exploring)
            return false;
        PaperLanding.Visit(GetMapOption(i, j) == 1);
        return true;
    }
}
