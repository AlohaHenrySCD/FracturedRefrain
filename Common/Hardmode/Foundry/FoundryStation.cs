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

    internal static void Place(Point node, StationKind kind, bool upgrade)
    {
        ushort id = (ushort)ModContent.TileType<FoundryStation>();
        Tile center = Main.tile[node.X, node.Y];
        if (upgrade && (center.HasTile
            ? center.TileType != id || center.TileFrameX != 18 * (int)kind || center.TileFrameY != 0
            : center.LiquidAmount != 0 || center.HasActuator || center.IsActuated)) return;
        for (int dx = -1; dx <= 1; dx++)
        for (int dy = -1; dy <= 1; dy++)
        {
            Tile tile = Main.tile[node.X + dx, node.Y + dy];
            if (upgrade && (tile.HasTile || tile.LiquidAmount != 0 || tile.HasActuator || tile.IsActuated)) continue;
            // ResetToType erases wires. Preserve player wiring in legacy factories.
            if (upgrade)
            {
                tile.HasTile = true;
                tile.TileType = id;
            }
            else tile.ResetToType(id);
            tile.TileFrameX = (short)(18 * (int)kind);
            tile.TileFrameY = (short)(dx == 0 && dy == 0 ? 0 : 18);
        }
    }

    internal static bool Resolve(StationKind kind, int x, int y, out int destination)
    {
        destination = -1;
        var plan = new FoundryPlan(FoundryWorld.Bounds);
        Point node = plan.Node(kind);
        if (kind is StationKind.Lift or StationKind.Freight)
        {
            int floor = kind == StationKind.Freight ? 2 : System.Math.Abs(y - node.Y) <= 1 ? 0 : 1;
            node = plan.Landing(floor);
            destination = WorkshopRules.Destination(floor, y - node.Y + 1);
        }
        if (!WorkshopRules.InStation(x - node.X, y - node.Y)) return false;
        bool Matches(Tile tile, int frameY) => tile.HasTile && tile.TileType == ModContent.TileType<FoundryStation>()
            && tile.TileFrameX == (int)kind * 18 && tile.TileFrameY == frameY;
        return Matches(Main.tile[node.X, node.Y], 0) &&
            Matches(Main.tile[x, y], node.X == x && node.Y == y ? 0 : 18);
    }

    private static int Slot(int i, int j) => Main.tile[i,j].TileFrameX / 18;
    public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
    public override bool CanExplode(int i, int j) => false;
    public override bool CanReplace(int i, int j, int type) => false;
    public override void ModifyLight(int i, int j, ref float r, ref float g, ref float b)
    {
        if (Main.tile[i, j].TileFrameY != 0) return;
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
        var kind = (StationKind)slot;
        string label = kind.ToString();
        if (!FoundryWorld.Bounds.IsEmpty && Resolve(kind, i, j, out int destination) && destination >= 0)
            label = "ToFloor" + destination;
        if (kind == StationKind.Switch && Workshop.Restored)
            label = Workshop.Recruiting ? "Stop" : "Hire";
        p.cursorItemIconText = Language.GetTextValue(Expedition.Prefix + "Workstations." + label);
    }

    public override bool RightClick(int i, int j)
    {
        if (Main.netMode != NetmodeID.Server)
            Expedition.Request(ExpeditionAction.Workshop, (byte)Slot(i,j), i,j);
        return true;
    }

    public override bool PreDraw(int i, int j, SpriteBatch batch)
    {
        if (Main.netMode == NetmodeID.Server || Main.tile[i, j].TileFrameY != 0) return false;
        int slot = Slot(i,j);
        if ((uint)slot > (uint)StationKind.Vault) return false;
        var pos = new Vector2(i * 16 + 8 - (int)Main.screenPosition.X, j * 16 + 8 - (int)Main.screenPosition.Y);
        if (!Main.drawToScreen) pos += new Vector2(Main.offScreenRange);
        var frame = new Rectangle(slot * FrameSize, 0, FrameSize, FrameSize);
        Color tint = Color.Lerp(Lighting.GetColor(i, j), Color.White, .65f);
        batch.Draw(TextureAssets.Tile[Type].Value, pos, frame, tint, 0f,
            new Vector2(FrameSize * .5f), 1f, SpriteEffects.None, 0f);
        Workshop.DrawProcess(batch, (StationKind)slot, pos);
        return false;
    }
}
