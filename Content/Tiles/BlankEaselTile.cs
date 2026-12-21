using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Consumables;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;

namespace FracturedRefrain.Content.Tiles;

public sealed class BlankEaselTile : LibraryFurniture
{
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        Main.tileLighted[Type] = true;
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        if (!NPC.downedGolemBoss)
            tileFrameX += 54;
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        r = 0.56f;
        g = NPC.downedGolemBoss ? 0.46f : 0.08f;
        b = NPC.downedGolemBoss ? 0.34f : 0.08f;
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Player player = Main.LocalPlayer;
        if (player.HeldItem.type == ModContent.ItemType<BlankSketchbook>())
            TrySummonBlankNotebook(player);
        else
            Tell(player, NPC.downedGolemBoss ? "Ready" : "Sealed");
        return true;
    }
}
