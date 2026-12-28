using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FracturedRefrain.Common.Hardmode.Outings;

public abstract class Souvenir(int index) : ModItem
{
    public override string LocalizationCategory => "Outings.Items";
    public override void SetDefaults()
    {
        Item.DefaultToPlaceableTile(ModContent.TileType<WindowBox>(), index);
        Item.width = 32;
        Item.height = 20;
        Item.rare = ItemRarityID.LightRed;
    }
    public override void AddRecipes() => CreateRecipe().AddRecipeGroup(RecipeGroupID.Wood, 4)
        .AddIngredient(ItemID.Glass, 2).AddIngredient(ItemID.Torch)
        .AddTile(TileID.WorkBenches).AddCondition(OutingLog.Stamp(index)).Register();
}

public sealed class FerryBox() : Souvenir(0);
public sealed class PrismBox() : Souvenir(1);
public sealed class HorizonBox() : Souvenir(2);
public sealed class DuneBox() : Souvenir(3);
public sealed class FootprintBox() : Souvenir(4);
public sealed class PicnicBox() : Souvenir(5);

public sealed class WindowBox : UnpaddedTile
{
    private static Asset<Texture2D> cached;
    public override void Load()
    {
        if (!Main.dedServ) cached = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Outings/AlbumCart");
    }
    public override void Unload() => cached = null;

    public override string LocalizationCategory => "Outings.Tiles";

    internal static Rectangle Panel(int index) => new(index * 48, 0, 48, 32);

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        TileID.Sets.FramesOnKillWall[Type] = true;
        TileObjectData data = TileObjectData.newTile;
        data.CopyFrom(TileObjectData.Style3x2);
        data.AnchorBottom = AnchorData.Empty;
        data.AnchorWall = true;
        data.StyleHorizontal = true;
        data.StyleWrapLimit = 6;
        data.CoordinateHeights = [16, 16];
        TileObjectData.addTile(Type);
        AddMapEntry(Color.PaleGoldenrod, CreateMapEntryName());
    }

    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Tile tile = Main.tile[i,j];
        if (tile.TileFrameX % 54 != 18 || tile.TileFrameY != 0) return;
        (r,g,b) = (tile.TileFrameX / 54) switch
        {
            0 => (.38f, .68f, .9f), 1 => (.88f, .38f, .58f), 2 => (.55f, .4f, .84f),
            3 => (.95f, .6f, .27f), 4 => (.42f, .89f, .92f), _ => (.35f, .87f, .5f)
        };
    }

    internal static bool CompleteAt(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 1) || !WorldGen.InWorld(x + 17, y + 1, 1)) return false;
        int type = ModContent.TileType<WindowBox>();
        for (int col = 0; col < 18; col++)
        for (int row = 0; row < 2; row++)
        {
            Tile t = Main.tile[x + col, y + row];
            if (!t.HasTile || t.TileType != type || t.TileFrameX != col * 18 || t.TileFrameY != row * 18)
                return false;
        }
        return true;
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server) return true;
        Tile tile = Main.tile[i,j];
        int index = tile.TileFrameX / 54;
        if ((uint)index >= 6) return false;
        int x = i - tile.TileFrameX / 18, y = j - tile.TileFrameY / 18;
        string key = OutingLog.Has(6) && CompleteAt(x, y)
            ? Expedition.Has(Record.Reader) ? "Passenger" : "Train"
            : "Note" + index;
        Main.NewText(Language.GetTextValue(OutingLog.Prefix + key), Color.Wheat);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch batch)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Tile t = Main.tile[i,j];
        int index = t.TileFrameX / 54;
        if ((uint)index >= 6 || t.TileFrameX % 54 != 0 || t.TileFrameY != 0) return false;
        Vector2 top = new Vector2(i * 16, j * 16) - Main.screenPosition;
        if (!Main.drawToScreen) top += new Vector2(Main.offScreenRange);
        batch.Draw(TextureAssets.Tile[Type].Value, top, Panel(index), Color.White);
        return false;
    }

    public override void PostDraw(int i, int j, SpriteBatch batch)
    {
        if (Main.netMode == NetmodeID.Server || !OutingLog.Has(6)) return;
        Tile tile = Main.tile[i,j];
        if (tile.TileFrameX != 0 || tile.TileFrameY != 0 || !CompleteAt(i,j)) return;
        // The little car belongs to the display. It has no hitbox, passengers or inventory.
        int tick = (int)(Main.GameUpdateCount % 720);
        if (tick >= 360) return;
        var cart = cached.Value;
        Vector2 pos = new Vector2(i * 16 + tick * 260f / 360f, j * 16 - cart.Height) - Main.screenPosition;
        if (!Main.drawToScreen) pos += new Vector2(Main.offScreenRange);
        batch.Draw(cart, pos, Color.White);
    }
}
