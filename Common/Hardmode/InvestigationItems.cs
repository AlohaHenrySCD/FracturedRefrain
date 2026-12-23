using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Hardmode;

public abstract class Exhibit : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 26;
        Item.rare = ItemRarityID.Pink;
        Item.useTime = Item.useAnimation = 22;
        Item.useStyle = ItemUseStyleID.HoldUp;
    }
    private protected Recipe Copy(Record record) => CreateRecipe().AddIngredient(ItemID.Book)
        .AddTile(TileID.Bookcases).AddCondition(new Condition(Language.GetText(Expedition.Prefix + "Copies"),
            () => Expedition.Has(record)));
    protected bool Local(Player p) => Main.netMode != NetmodeID.Server && Main.myPlayer == p.whoAmI;
}

public sealed class SignedBall : Exhibit
{
    public override void SetStaticDefaults() =>
        ItemID.Sets.ShimmerTransformToItem[Type] = ModContent.ItemType<OldAdmission>();
    public override void AddRecipes() => Copy(Record.Captain).AddIngredient(ItemID.BeachBall).Register();
    public override bool? UseItem(Player player)
    {
        if (Local(player)) Expedition.Tell(player, "Shimmer");
        return true;
    }
}

public sealed class OldAdmission : Exhibit
{
    public override bool? UseItem(Player player)
    {
        if (Local(player)) Expedition.Request(ExpeditionAction.Ticket);
        return true;
    }
}

public sealed class WorkOrder : Exhibit
{
    public override void AddRecipes() => Copy(Record.Engineer).Register();
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<OrderPrint>());
        Item.width = 32;
        Item.height = 24;
    }
}

// Leave world frame coordinates intact. The artwork has no gaps between 16-pixel tiles.
public abstract class UnpaddedTile : ModTile
{
    public override bool PreDrawPlacementPreview(int i, int j, SpriteBatch spriteBatch, ref Rectangle frame,
        ref Vector2 position, ref Color color, bool validPlacement, ref SpriteEffects spriteEffects)
    {
        frame = new Rectangle(frame.X / 18 * 16, frame.Y / 18 * 16, 16, 16);
        return true;
    }

    public override void SetDrawPositions(int i, int j, ref int width, ref int offsetY, ref int height,
        ref short tileFrameX, ref short tileFrameY)
    {
        tileFrameX = (short)(tileFrameX / 18 * 16);
        tileFrameY = (short)(tileFrameY / 18 * 16);
        height = 16;
    }
}

public sealed class OrderPrint : UnpaddedTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        TileID.Sets.FramesOnKillWall[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style3x2);
        TileObjectData.newTile.AnchorBottom = Terraria.DataStructures.AnchorData.Empty;
        TileObjectData.newTile.AnchorWall = true;
        TileObjectData.addTile(Type);
        AddMapEntry(Color.LightSteelBlue, CreateMapEntryName());
    }
    public override bool RightClick(int i, int j)
    {
        if (Main.netMode != NetmodeID.Server)
            Expedition.Tell(Main.LocalPlayer, "Blueprint");
        return true;
    }
}

public sealed class SurveyLens : Exhibit
{
    public override void AddRecipes() => Copy(Record.Engineer).AddIngredient(ItemID.Glass, 2).Register();
    public override bool? UseItem(Player player)
    {
        if (Local(player)) Expedition.Request(ExpeditionAction.Survey);
        return true;
    }
}

public sealed class RepairProbe : Exhibit
{
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<SurveyRelay>());
        Item.width = Item.height = 22;
    }
    public override void AddRecipes() => Copy(Record.Engineer).AddIngredient(ItemID.Wire, 3).Register();
}

public sealed class SurveyRelay : UnpaddedTile
{
    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        TileObjectData.newTile.CopyFrom(TileObjectData.Style1x1);
        TileObjectData.addTile(Type);
        AddMapEntry(Color.Gold, CreateMapEntryName());
    }
    public override void HitWire(int i, int j)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && Expedition.Has(Record.Engineer | Record.West | Record.East)
            && Expedition.AtSeam(i, j))
            Expedition.Mark(Record.Seam);
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode != NetmodeID.Server)
            Expedition.Tell(Main.LocalPlayer, !Expedition.AtSeam(i,j) ? "Misplaced" :
                Expedition.Has(Record.Seam) ? "Powered" : "Power");
        return true;
    }
}

public sealed class ReaderIndex : Exhibit
{
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Book).AddIngredient(ItemID.FallenStar)
        .AddTile(TileID.Bookcases).AddCondition(Condition.Hardmode).Register();

    public override bool AltFunctionUse(Player player) => true;
    public override bool? UseItem(Player p)
    {
        if (!Local(p)) return true;
        if (p.altFunctionUse == 2)
            InquiryJournal.Toggle();
        else
            Expedition.Request(ExpeditionAction.Archives, 0, Player.tileTargetX, Player.tileTargetY);
        return true;
    }
}

public sealed class UnfinishedPortrait : Exhibit
{
    public override void AddRecipes()
    {
        Copy(Record.Notebook).Register();
        // A world predating the library has neither a vault nor a boss spawn point.
        CreateRecipe().AddIngredient(ItemID.Book, 3).AddIngredient(ItemID.Ectoplasm, 4)
            .AddCondition(Condition.DownedGolem).AddTile(TileID.Bookcases)
            .AddCondition(new Condition(Language.GetText(Expedition.Prefix + "Lost"),
                () => !GrandLibraryWorldSystem.HasLibrary || GrandLibraryWorldSystem.DownedBlankNotebook))
            .Register();
    }
    public override bool AltFunctionUse(Player player) => true;
    public override bool? UseItem(Player p)
    {
        if (!Local(p)) return true;
        int x = Player.tileTargetX, y = Player.tileTargetY;
        if (p.altFunctionUse == 2)
        {
            if (!Main.hardMode) Expedition.Tell(p, "TooEarly");
            else if (Expedition.Has(Record.Message) || !Expedition.CanOverlay(p))
                Expedition.Tell(p, Expedition.ReaderHint(p));
            else TicketPuzzle.Turn();
        }
        else if (Expedition.Has(Record.Message))
            Expedition.Request(ExpeditionAction.Card, 0, x, y);
        else
            Expedition.Request(ExpeditionAction.Overlay, TicketPuzzle.Rotation, x, y);
        return true;
    }
}

public sealed class BarnabyCard : Exhibit
{
    public override void AddRecipes() => Copy(Record.Reader).Register();
    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.accessory = true;
    }
    public override bool? UseItem(Player p)
    {
        if (Local(p)) Expedition.Tell(p, "Borrower");
        return true;
    }
    public override void UpdateAccessory(Player p, bool hideVisual)
    {
        p.findTreasure = true;
    }
}

public sealed class SkyOptic : Exhibit
{
    public override void AddRecipes() => Copy(Record.Seam).AddIngredient(ItemID.Glass, 2).Register();
    public override bool? UseItem(Player p)
    {
        if (Local(p)) Expedition.Request(ExpeditionAction.Inspect);
        return true;
    }
}
