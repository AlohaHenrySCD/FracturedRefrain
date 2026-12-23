using System;
using FracturedRefrain.Content.Items.Tools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class DuckPlummet : ModProjectile
{
    internal const int Width = 32, Height = 24;
    private const int Reach = 12 * 16, MaxLine = 54 * 16, Lifetime = 720;
    // Sprite strip: plummet / surface icons, then the counter's digits and plus sign.
    private enum Stop { Lowering, Solid, Platform, Water, Honey, Lava, Shimmer, Limit }
    private int syncCooldown;
    private bool pendingSync;

    public override string LocalizationCategory => "PlumbDuck.Projectiles";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = MaxLine + 48;
        Main.projFrames[Type] = 19;
    }

    public override void SetDefaults()
    {
        Projectile.width = Width;
        Projectile.height = Height;
        Projectile.aiStyle = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.netImportant = true;
        Projectile.timeLeft = Lifetime;
    }

    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;
    public override bool ShouldUpdatePosition() => false;

    private static bool Loaded(int x, int y) => WorldGen.InWorld(x, y, 1) &&
        (Main.netMode != NetmodeID.MultiplayerClient || Main.sectionManager.TileLoaded(x, y));

    private static float LiquidTop(int y, Tile tile) =>
        y * 16 + (255 - tile.LiquidAmount) * (16f / 255f);

    private static Stop Surface(Tile tile)
    {
        if (!tile.HasUnactuatedTile)
            return Stop.Lowering;
        // Platforms use frame Y for material. Only top-only furniture needs a row check.
        if (Main.tileSolidTop[tile.TileType])
            return Main.tileSolid[tile.TileType] || tile.TileFrameY == 0 ? Stop.Platform : Stop.Lowering;
        return Main.tileSolid[tile.TileType] ? Stop.Solid : Stop.Lowering;
    }

    private static bool ClearAnchor(Vector2 at)
    {
        Point start = (at - new Vector2(Width / 2, Height / 2)).ToTileCoordinates();
        Point end = (at + new Vector2(Width / 2 - 1, Height / 2 - 1)).ToTileCoordinates();
        for (int x = start.X; x <= end.X; x++)
        for (int y = start.Y; y <= end.Y; y++)
        {
            if (!Loaded(x, y))
                return false;
            Tile tile = Main.tile[x, y];
            if (Surface(tile) != Stop.Lowering ||
                tile.LiquidAmount > 0 && LiquidTop(y, tile) < at.Y + Height / 2)
                return false;
        }
        return true;
    }

    internal static bool CanPlace(Vector2 from, Vector2 at)
    {
        if (Vector2.DistanceSquared(from, at) > Reach * Reach || !ClearAnchor(at))
            return false;

        Point start = Vector2.Min(from, at).ToTileCoordinates();
        Point end = Vector2.Max(from, at).ToTileCoordinates();
        for (int x = start.X; x <= end.X; x++)
        for (int y = start.Y; y <= end.Y; y++)
            if (Collision.CheckAABBvLineCollision(new Vector2(x * 16, y * 16), new Vector2(16), from, at) &&
                (!Loaded(x, y) || Surface(Main.tile[x, y]) != Stop.Lowering))
                return false;

        return TryMeasure(at, out _, out _);
    }

    private static bool TryMeasure(Vector2 at, out float length, out Stop stop)
    {
        length = MaxLine;
        stop = Stop.Limit;
        Point origin = at.ToTileCoordinates();
        // Include a contact exactly at the end of the line. Only open air earns 54+.
        for (int y = origin.Y; y * 16 <= at.Y + MaxLine; y++)
        {
            if (!Loaded(origin.X, y))
                return false;

            Tile tile = Main.tile[origin.X, y];
            float distance = y * 16 - at.Y;
            Stop surface = Surface(tile);
            if (surface == Stop.Lowering)
            {
                if (tile.LiquidAmount == 0)
                    continue;
                distance = LiquidTop(y, tile) - at.Y;
                if (distance > MaxLine)
                    break;
                surface = tile.LiquidType switch
                {
                    LiquidID.Honey => Stop.Honey,
                    LiquidID.Lava => Stop.Lava,
                    LiquidID.Shimmer => Stop.Shimmer,
                    _ => Stop.Water
                };
            }
            length = distance;
            stop = surface;
            break;
        }
        return true;
    }

    public override void AI()
    {
        // ai[0..2] are age, line length in pixels and stop icon. Server also advances
        // the clock and free descent so a join sync includes both, even mid-drop.
        int owner = Projectile.owner;
        if ((uint)owner >= Main.maxPlayers || !Main.player[owner].active ||
            Main.player[owner].dead || ++Projectile.ai[0] >= Lifetime)
        {
            Projectile.Kill();
            return;
        }

        ref float line = ref Projectile.ai[1];
        ref float icon = ref Projectile.ai[2];
        float next = Math.Min(line + 12, MaxLine);
        if (owner != Main.myPlayer)
        {
            if (icon == (int)Stop.Lowering)
                line = next;
            return;
        }

        Vector2 at = Projectile.Center;
        if (!ClearAnchor(at) || !TryMeasure(at, out float length, out Stop stop))
        {
            Projectile.Kill();
            return;
        }

        if (next < length)
            stop = Stop.Lowering;
        float updated = Math.Min(next, length);
        pendingSync |= icon != (int)stop || (stop != Stop.Lowering && line != updated);
        line = updated;
        icon = (int)stop;
        // Coalesce moving liquid levels, always delivering the final change.
        if (syncCooldown > 0)
            syncCooldown--;
        if (pendingSync && syncCooldown == 0)
        {
            Projectile.netUpdate = true;
            pendingSync = false;
            syncCooldown = 10;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        Vector2 pivot = (Projectile.Center - Main.screenPosition).Floor();
        int line = (int)MathHelper.Clamp(Projectile.ai[1], 0, MaxLine);
        int icon = Math.Clamp((int)Projectile.ai[2], 0, (int)Stop.Limit);
        Texture2D strip = TextureAssets.Projectile[Type].Value;
        SpriteEffects flip = Main.LocalPlayer.gravDir < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;

        void Stamp(int frame, Vector2 center, SpriteEffects effects) =>
            Main.EntitySpriteDraw(strip, center, new Rectangle(0, frame * 16, 16, 16),
                Color.White, 0, new Vector2(8), 1f, effects);

        void Bar(Vector2 topLeft, int width, int height, Color color) =>
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,
                new Rectangle((int)topLeft.X, (int)topLeft.Y, width, height), new Rectangle(0, 0, 1, 1), color);

        // The graduations are measured from the same anchor as the numeric display.
        Color brass = new(255, 214, 125);
        Color enamel = new(111, 244, 227);
        for (int y = 16; y <= line - 18; y += 8)
        {
            bool mark = y % (5 * 16) == 0;
            Bar(pivot + new Vector2(mark ? -3 : -1, y - 2), mark ? 6 : 2, 4,
                mark ? enamel : brass * 0.8f);
        }
        Stamp(0, pivot + new Vector2(0, line - 8), SpriteEffects.None);
        int item = ModContent.ItemType<PlumbDuck>();
        Main.instance.LoadItem(item);
        Main.EntitySpriteDraw(TextureAssets.Item[item].Value, pivot, null, Color.White, 0,
            new Vector2(Width / 2, Height / 2), 1f, SpriteEffects.None);

        Vector2 card = pivot - new Vector2(24, 34);
        Color trim = icon is (int)Stop.Lowering or (int)Stop.Limit ? brass : enamel;
        Bar(card, 48, 20, new Color(68, 38, 54));
        Bar(card + new Vector2(2, 0), 44, 2, trim);
        Bar(card + new Vector2(2, 18), 44, 2, trim * 0.8f);
        Bar(card + new Vector2(2), 44, 16, new Color(36, 30, 46));
        Bar(card + new Vector2(19, 4), 1, 12, trim * 0.6f);
        Stamp(icon, card + new Vector2(11, 10), flip);
        int depth = line / 16;
        bool plus = icon == (int)Stop.Limit;
        int ones = depth >= 10 && !plus ? 36 : 32;
        if (depth >= 10)
            Stamp(8 + depth / 10, card + new Vector2(ones - 8, 10), flip);
        Stamp(8 + depth % 10, card + new Vector2(ones, 10), flip);
        if (plus)
            Stamp(18, card + new Vector2(ones + 8, 10), flip);
        return false;
    }
}
