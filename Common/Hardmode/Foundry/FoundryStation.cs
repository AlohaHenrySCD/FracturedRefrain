using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Foundry;

internal enum StationKind : byte
{
    Desk, Locker, Stores, BladePress, GunPress, Blower, Lamp, Pump, Furnace,
    Switch, Freight, Lift, Scrap, Secret, Vault
}

public sealed class FoundryStation : ModTile
{
    // World frames keep their 18-pixel stride. Each node is two tiles above the floor.
    private const int FrameSize = 48;

    public override void SetStaticDefaults()
    {
        Main.tileFrameImportant[Type] = true;
        Main.tileLighted[Type] = true;
        Main.tileLavaDeath[Type] = false;
        TileID.Sets.DrawsWalls[Type] = true;
        AddMapEntry(Color.Orange, CreateMapEntryName());
    }

    internal static void Place(int x, int y, StationKind kind)
    {
        Tile tile = Main.tile[x, y];
        tile.ResetToType((ushort)ModContent.TileType<FoundryStation>());
        tile.TileFrameX = (short)(18 * (int)kind);
        tile.TileFrameY = 0;
    }

    private static int Slot(int i, int j) => Main.tile[i,j].TileFrameX / 18;
    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool CanReplace(int i, int j, int type) => false;
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        (r,g,b) = Main.hardMode ? (.86f,.39f,.12f) : (.26f,.19f,.08f);
    }

    public override void MouseOver(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server) return;
        int slot = Slot(i,j);
        if ((uint)slot > (uint)StationKind.Vault) return;
        Player p = Main.LocalPlayer;
        p.noThrow = 2;
        p.cursorItemIconEnabled = true;
        p.cursorItemIconID = -1;
        p.cursorItemIconText = Language.GetTextValue(Expedition.Prefix + "Workstations." + (StationKind)slot);
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode != NetmodeID.Server)
            Expedition.Request(ExpeditionAction.Workshop, (byte)Slot(i,j), i,j);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch batch)
    {
        int slot = Slot(i,j);
        if (Main.netMode == NetmodeID.Server || (uint)slot > (uint)StationKind.Vault) return false;
        var pos = new Vector2(i * 16 + 8 - (int)Main.screenPosition.X, j * 16 + 8 - (int)Main.screenPosition.Y);
        if (!Main.drawToScreen) pos += new Vector2(Main.offScreenRange);
        var frame = new Rectangle(slot * FrameSize, 0, FrameSize, FrameSize);
        Color tint = Color.Lerp(Lighting.GetColor(i, j), Color.White, .65f);
        batch.Draw(TextureAssets.Tile[Type].Value, pos, frame, tint, 0f,
            new Vector2(FrameSize * .5f), 1f, SpriteEffects.None, 0f);
        Workshop.DrawProcess(batch, (StationKind)slot, pos);
        return false;
    }

    internal static void DrawIcon(SpriteBatch batch, int id, Vector2 center, float size)
    {
        Main.instance.LoadItem(id);
        Texture2D tex = TextureAssets.Item[id].Value;
        batch.Draw(tex, center, null, Color.White, 0f, tex.Size() * .5f,
            size / System.Math.Max(tex.Width, tex.Height), SpriteEffects.None, 0f);
    }
}
