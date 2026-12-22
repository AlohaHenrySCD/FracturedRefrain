using System;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using static FracturedRefrain.Common.Systems.GrandLibraryBuilder;
using static FracturedRefrain.Common.Systems.GrandLibraryWorldSystem;
using static FracturedRefrain.Common.Visuals.GrandLibraryView;

namespace FracturedRefrain.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class GrandLibraryExploration : ModPlayer
{
    internal TagCompound Visits { get; private set; } = new();

    public override void SaveData(TagCompound tag)
    {
        if (Visits.Count > 0)
            tag["Visits"] = Visits;
    }

    public override void LoadData(TagCompound tag) => Visits = tag.GetCompound("Visits");
}

[Autoload(Side = ModSide.Client)]
public sealed class GrandLibraryFog : ModSystem
{
    private const long Shaft = 1L << CellCount, Gallery = Shaft << 1;
    private const long Foyer = 3L << Entrance;
    private const int Sight = 10;
    private Rectangle bounds;
    private string key;
    private long visited;

    // ExportToMiniMap uses worker threads. Publish the bounds and their pixels together.
    private sealed record MapMask(Rectangle Bounds, Color[] Hidden)
    {
        public int Index(int x, int y) => (y - Bounds.Top) * Bounds.Width + x - Bounds.Left;
    }

    private volatile MapMask mapMask;
    private Color[] pixels;
    private Texture2D mask;
    private Point preview;
    private bool dirty, showChain;

    public override void Load() => On_WorldMap.UpdateLighting += MapLighting;

    public override void Unload()
    {
        On_WorldMap.UpdateLighting -= MapLighting;
        if (mask is { } texture)
            Main.QueueMainThreadAction(texture.Dispose);
        mask = null;
    }

    public override void ClearWorld()
    {
        mapMask = null;
        bounds = Rectangle.Empty;
        key = null;
        visited = 0;
        preview = default;
        showChain = false;
    }

    // The original teleport-only vault was 164 x 126. Never cover edited or legacy terrain.
    private static bool Enabled => HasLibrary && !DownedBlankNotebook &&
        VaultBounds is { Width: 164, Height: 184 } && ShaftBounds.Height == 15 &&
        ShaftBounds.Center.X == VaultBounds.Center.X;

    // Both vanilla lighting engines export nearby lamps to the map, including through
    // closed walls. Filter only new samples. Never erase a player's existing map.
    private bool MapLighting(On_WorldMap.orig_UpdateLighting orig, WorldMap map, int x, int y, byte light)
    {
        MapMask current = mapMask;
        if (current != null)
        {
            if (current.Bounds.Contains(x, y) && current.Hidden[current.Index(x, y)].A != 0)
                return false;
        }
        else if (Enabled && (VaultBounds.Contains(x, y) || ShaftBounds.Contains(x, y)))
            return false; // Light export can precede the first player update.
        return orig(map, x, y, light);
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !Main.LocalPlayer.active || !Enabled)
        {
            ClearWorld();
            return;
        }

        Player player = Main.LocalPlayer;
        Point p = player.Center.ToTileCoordinates();
        bool reset = bounds.Location != new Point(VaultBounds.Left, ShaftBounds.Top) || key == null;
        if (reset)
        {
            bounds = Rectangle.Union(ShaftBounds, VaultBounds);
            key = $"{Main.ActiveWorldFileData.UniqueId:N}/{Main.worldID}/{bounds.X}/{bounds.Y}";
            visited = player.GetModPlayer<GrandLibraryExploration>().Visits.GetLong(key);
        }

        bool inside = !player.dead && !player.ghost && (ShaftBounds.Contains(p) || VaultBounds.Contains(p));
        Point next = inside ? p : default;
        if (!reset && next == preview && showChain == BookshelfOpen)
            return;
        showChain = BookshelfOpen;

        long before = visited;
        if (inside)
            visited |= Entered(p);
        if (visited != before)
            player.GetModPlayer<GrandLibraryExploration>().Visits[key] = visited;
        if (reset || visited != before)
            Rebuild();
        preview = next;
        dirty = true;
    }

    private static long Entered(Point p)
    {
        if (ShaftBounds.Contains(p))
            return Shaft;
        if (p.Y >= VaultBounds.Bottom - 94)
            return Gallery;

        // The middle of a three-tile passage belongs to both ends. A solid
        // partition cannot trigger its far room while walking alongside it.
        long rooms = 0;
        for (int i = 0; i < CellCount; i++)
        {
            Rectangle room = Room(i);
            room.Inflate(2, 2);
            if (room.Contains(p))
                rooms |= 1L << i;
        }
        return (rooms & Foyer) != 0 ? rooms | Foyer : rooms;
    }

    private void Rebuild()
    {
        MapMask next = new(bounds, new Color[bounds.Width * bounds.Height]);
        void Paint(Rectangle area, Color color)
        {
            for (int y = area.Top; y < area.Bottom; y++)
                Array.Fill(next.Hidden, color, next.Index(area.Left, y), area.Width);
        }

        pixels ??= new Color[next.Hidden.Length];
        Paint(VaultBounds, Color.Black);
        Paint(ShaftBounds, Color.Black);
        if ((visited & Shaft) != 0)
            Paint(ShaftBounds, Color.Transparent);
        if ((visited & Gallery) != 0)
            Paint(new Rectangle(VaultBounds.Left, bounds.Bottom - 94, bounds.Width, 94), Color.Transparent);

        for (int i = 0; i < CellCount; i++)
        {
            if ((visited & (1L << i)) == 0)
                continue;
            Rectangle room = Room(i);
            // Include the shared walls and open passages, stopping at the next interior.
            room.Inflate(3, 3);
            if (i % Columns == Columns - 1)
                room.Width++;
            if (i >= CellCount - Columns)
                room.Height++;
            Paint(room, Color.Transparent);
        }
        mapMask = next;
    }

    private void UpdateMask(MapMask current)
    {
        current.Hidden.CopyTo(pixels, 0);
        // A handhold is visible through the open shelf before the first descent.
        if (showChain)
            for (int y = bounds.Top; y < bounds.Top + 2; y++)
                Array.Clear(pixels, current.Index(BookshelfOrigin.X, y), 4);

        if (preview != default)
        {
            Rectangle near = new(preview.X - Sight, preview.Y - Sight, Sight * 2 + 1, Sight * 2 + 1);
            near = Rectangle.Intersect(bounds, near);
            for (int y = near.Top; y < near.Bottom; y++)
                for (int x = near.Left; x < near.Right; x++)
                {
                    int index = current.Index(x, y);
                    if (current.Hidden[index].A == 0)
                        continue;
                    float distance = Vector2.Distance(preview.ToVector2(), new Vector2(x, y));
                    if (distance <= 2 || distance < Sight && Collision.CanHitLine(
                        preview.ToWorldCoordinates(), 1, 1, new Point(x, y).ToWorldCoordinates(), 1, 1))
                        pixels[index] = Color.Black * MathHelper.SmoothStep(0, 1, (distance - 6) / (Sight - 6));
                }
        }
        mask ??= new Texture2D(Main.instance.GraphicsDevice, bounds.Width, bounds.Height);
        mask.SetData(pixels);
        dirty = false;
    }

    private bool PrepareDraw(bool foreground, out Rectangle area)
    {
        area = default;
        MapMask current = mapMask;
        if (current == null || Main.netMode == NetmodeID.Server || Main.gameMenu || Main.mapFullscreen || !Enabled)
            return false;
        area = Screen(current.Bounds);
        if (!area.Intersects(new Rectangle(0, 0, Main.screenWidth, Main.screenHeight)))
            return false;

        // Outside, hide remote players and drops too. As soon as the local player
        // touches the shaft or vault, draw behind players and incoming projectiles.
        Player player = Main.LocalPlayer;
        Rectangle avatar = player.Hitbox;
        avatar.Offset(-(int)Main.screenPosition.X, -(int)Main.screenPosition.Y);
        bool inside = avatar.Intersects(Screen(VaultBounds)) || avatar.Intersects(Screen(ShaftBounds));
        if (foreground == inside)
            return false;

        // The notebook targets the entire vault and draws behind tiles. Temporarily
        // uncover terrain during combat without adding anything to the player's map.
        if (inside && NPC.AnyNPCs(ModContent.NPCType<BlankNotebookBoss>()))
            return false;
        if (dirty)
            UpdateMask(current);
        return true;
    }

    internal void DrawForeground(SpriteBatch batch)
    {
        if (PrepareDraw(true, out Rectangle area))
            batch.Draw(mask, area, Color.White);
    }

    public override void PostDrawTiles()
    {
        if (!PrepareDraw(false, out Rectangle area))
            return;
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            Main.spriteBatch.Draw(mask, area, Color.White);
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }
}
