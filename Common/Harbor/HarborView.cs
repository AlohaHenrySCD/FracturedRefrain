using System;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

[Autoload(Side = ModSide.Client)]
public sealed partial class HarborView : ModSystem
{
    private static readonly Color Rope = new(82, 61, 75);
    private static readonly Color Gold = new(254, 187, 98);
    private static readonly Color White = new(255, 242, 201);
    private static readonly Color Glow = new(117, 219, 255);
    private static readonly Color Dark = new(30, 38, 66);
    private static readonly Color[] Canvas = [new(218, 73, 55), new(70, 166, 172), new(224, 177, 74), new(139, 105, 206)];
    private static readonly Color[] Timber = [new(125, 69, 54), new(57, 88, 109), new(87, 55, 77)];

    private static void Block(int x, int y, int w, int h, Color color) =>
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, y, w, h), color);

    private static void Line(int x, int y, int endX, int endY, Color color, int size = 2)
    {
        Vector2 diff = new(endX - x, endY - y);
        Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Vector2(x, y), new Rectangle(0, 0, 1, 1),
            color, diff.ToRotation(), Vector2.Zero, new Vector2(diff.Length(), size), SpriteEffects.None, 0);
    }

    private static void Star(int x, int y, Color color)
    {
        Block(x - 11, y - 1, 22, 2, color);
        Block(x - 1, y - 14, 2, 28, color);
        Block(x - 4, y - 4, 8, 8, color);
        Block(x - 2, y - 2, 4, 4, White);
    }

    public override void PostDrawTiles()
    {
        if (!HarborMap.Active || Main.gameMenu || Main.netMode == NetmodeID.Server)
            return;
        HarborPlayer visit = Main.LocalPlayer.GetModPlayer<HarborPlayer>();
        if (!visit.InAnyArcade && visit.Room < 0 && !HarborMap.InRegion(Main.LocalPlayer.Center))
            return;
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        int sx = (int)Main.screenPosition.X, sy = (int)Main.screenPosition.Y;
        int sea = HarborMap.Sea * 16 - sy;
        float time = Main.GlobalTimeWrappedHourly;
        int pulse = (int)(3 * MathF.Sin(3 * time));
        void Mark(Point tile, Color color) => Star(tile.X * 16 + 8 - sx, tile.Y * 16 - 82 - sy + pulse, color);
        if (visit.InArcade)
        {
            DrawBeacon(Main.spriteBatch, new Point(sx, sy), HarborArcade.Entry, true);
        }
        else if (visit.InNeonArcade)
            Mark(Grove.NeonExit, Glow);
        else if (visit.Room >= 0)
        {
            if (visit.Room == Grove.Secret && HarborSystem.LeafPlaced)
                GroveView.DrawLeaf();
            if (HarborSystem.LegacyRooms || Reveal > .5f)
                Mark(HarborRooms.Entry(visit.Room), Glow);
        }
        else
        {
            if (visit.Region == Grove.Region)
                GroveView.Pools(Main.spriteBatch, new(sx, sy), time);
            else if (SteelView.City == 0)
                HarborAurora.DrawMotes(Main.spriteBatch, time);
            if (visit.Region == 0)
            {
                int gate = HarborMap.ReturnGate.X * 16 + 8 - sx, y = HarborMap.ReturnGate.Y * 16 - sy;
                for (int i = 0; i < 32; i++)
                {
                    float t = i * MathHelper.TwoPi / 32 + time * .28f;
                    Block(gate + (int)(24 * MathF.Sin(t)), y - 44 + (int)(39 * MathF.Cos(t)), 3, 3, Glow);
                }
                Mark(HarborMap.ReturnGate, Glow);
                for (int id = 0; id < HarborMap.Count; id++)
                {
                    Point door = HarborCity.Door(id);
                    if (HarborSystem.Broken(id))
                    {
                        int x = door.X * 16 + 8 - sx, bottom = door.Y * 16 - sy;
                        Line(x - 26, bottom - 64, x + 26, bottom - 13, Rope, 9);
                        Line(x + 26, bottom - 64, x - 26, bottom - 13, Rope, 9);
                    }
                    Mark(door, HarborSystem.Broken(id) ? Color.Salmon : Gold);
                }
            }
            if (visit.Region == SteelMap.Region)
                for (int id = SteelRooms.First; id <= SteelRooms.Last; id++)
                    Mark(SteelRooms.Door(id), Gold);
            Mark(HarborMap.Landing(visit.Region), Glow);
            if (visit.Region == Grove.Region)
            {
                int post = Grove.Pier.X * 16 - sx + 58, top = Grove.Pier.Y * 16 - sy;
                Block(post - 4, top - 95, 8, 95, Rope);
                Block(post - 25, top - 65, 50, 25, Gold);
                Block(post - 22, top - 62, 44, 19, Dark);
                Block(post - 12, top - 53, 24, 3, Gold);
                Block(post + 8, top - 57, 5, 11, Gold);
                Color mist = new(161, 255, 137);
                Block(post - 11, top - 102, 22, 28, Dark);
                Block(post - 8, top - 98, 16, 20, mist);
                Block(post - 14, top - 104, 28, 5, Gold);
                Star(post, top - 88, mist);
                Lighting.AddLight(Grove.Pier.ToWorldCoordinates(58, -88), .24f, .62f, .19f);
            }
            int buoy = HarborShip.Marker(visit.Region) - sx;
            Block(buoy - 13, sea - 8 + pulse, 26, 10, Rope);
            Block(buoy - 9, sea - 13 + pulse, 18, 6, Gold);
            Block(buoy - 2, sea - 49 + pulse, 4, 36, Gold);
            Star(buoy, sea - 54 + pulse, White);
            int ship = (int)HarborShip.X - sx;
            if (HarborSystem.Built && HarborShip.Region == visit.Region && ship > -240 && ship < Main.screenWidth + 240)
            {
                if (visit.Region is Grove.Region or SteelMap.Region || visit.Region == 0 && HarborSystem.CompactQuay)
                    Gangplank(HarborShip.Mooring(visit.Region) - sx, sea, visit.Region, HarborSystem.Hull,
                        HarborShip.Plank, Block, Line);
                DrawShip(ship, sea, time, Appearance.Current, Block, Line, Star);
                DrawParts(ship, sea, time, 1);
            }
        }
        Main.spriteBatch.End();
    }

    internal static void Gangplank(int x, int y, int region, int hull, float amount,
        Action<int, int, int, int, Color> block, Action<int, int, int, int, Color, int> line)
    {
        if (amount <= 0)
            return;
        bool grove = region == Grove.Region;
        int edge = region is Grove.Region or SteelMap.Region ? HarborMap.Landing(region).X + 8 : HarborMap.PierEnd - 1;
        int start = x + edge * 16 - HarborShip.Mooring(region);
        int top = y - (HarborMap.Sea - HarborMap.Ground) * 16;
        int end = (int)MathHelper.Lerp(start, x - 86 - 8 * hull, amount);
        int bottom = (int)MathHelper.Lerp(top, y - 32, amount);
        Color trim = grove ? new Color(128, 184, 88) : Gold;
        line(start, top, end, bottom, Dark, 10);
        line(start, top, end, bottom, grove ? Rope : Gold, 5);
        line(start, top - 29, end, bottom - 29, trim, 3);
        for (int k = 0; k <= 3; k++)
        {
            int post = start + (end - start) * k / 3;
            int foot = top + (bottom - top) * k / 3;
            block(post, foot - 30, 4, 32, Dark);
            block(post - 1, foot - 31, 6, 4, Gold);
            if (grove)
            {
                block(post + 2, foot, 2, 14 + k * 4, trim);
                block(post - 2, foot + 7, 6, 4, trim);
            }
        }
    }

    internal readonly record struct Appearance(int Hull, int Sail, int Wear, int Heading = 0, float Thrust = 0)
    {
        internal static Appearance Current => new(HarborSystem.Hull, HarborSystem.Sail, HarborSystem.Wear,
            HarborShip.Heading, HarborShip.Thrust);
    }

    internal static void DrawParts(int x, int y, float time, float scale)
    {
        foreach (var slot in ShipModRegistry.Slots)
        {
            ShipMod mod = ShipModRegistry.Active(slot);
            if (mod?.Draw == null)
                continue;
            Vector2 offset = mod.Anchor switch
            {
                ShipAnchor.Prow => new(100, -38),
                ShipAnchor.Keel => new(0, -8),
                ShipAnchor.Mast => new(-53, -180),
                ShipAnchor.Helm => new(-38, -46),
                _ => Vector2.Zero
            };
            mod.Draw(new Vector2(x, y) + offset * scale, time);
        }
    }

    internal static void DrawShip(int x, int y, float time, Appearance look,
        Action<int, int, int, int, Color> block,
        Action<int, int, int, int, Color, int> line,
        Action<int, int, Color> star, bool wake = true)
    {
        int width = 108 + 8 * look.Hull;
        int draft = 6 + look.Hull * 2;
        int direction = look.Heading < 0 ? -1 : 1;
        Color boards = Timber[look.Hull], cloth = Canvas[look.Sail];
        for (int side = -1; side <= 1; side += 2)
        {
            int mast = x + side * 53;
            int height = side == -1 ? 186 : 161;
            line(mast, y - height, x + side * width, y - 39, Rope, 2);
            line(mast, y - height + 3, x, y - 42, Rope, 2);
            block(mast - 3, y - height, 6, height - 30, Rope);
            block(mast - 2, y - height, 2, height - 30, Gold);
            for (int k = 0; k < 13; k++)
                block(mast - direction * k * 2, y - height + (int)(Math.Sin(time * 5 - .4 * k) * 2), 2, 13 - k, cloth);
            for (int tier = 0; tier < 2; tier++)
            {
                int top = y - height + 19 + tier * 44;
                int half = 30 + tier * 10;
                for (int j = 0; j < 40; j += 2)
                {
                    int swell = (int)(MathF.Sin(j * MathHelper.Pi / 40) * (6 + 11 * look.Thrust + MathF.Sin(time * 2)));
                    int left = mast - half + direction * swell - j / 10;
                    block(left, top + j, half * 2 + j / 5, 2, Color.Lerp(White, cloth, .28f + j * .011f));
                    for (int rib = 0; rib <= 4; rib++)
                        block(left + rib * (half * 2 + j / 5) / 4, top + j, 2, 2, cloth);
                }
                block(mast - half - 5, top - 2, half * 2 + 10, 3, boards);
            }
            block(x + side * (width - 11) - 3, y - 58, 6, 26, Dark);
            star(x + side * (width - 11), y - 58, Gold);
        }
        star(x, y - 109, Glow);
        for (int j = 0; j <= 32 + draft; j += 2)
        {
            int half = width - j * j / 43;
            block(x - half, y - 32 + j, half * 2, 2, j < 4 || j == 26 ? Gold : j % 8 == 0 ? Dark : boards);
        }
        for (int i = -4; i <= 4; i++)
        {
            block(x + i * 20 - 5, y - 22, 10, 10, Dark);
            block(x + i * 20 - 3, y - 20, 6, 6, i + 4 < look.Wear ? Rope : Gold);
        }
        if (!wake)
            return;
        for (int i = 0; i < 36 * look.Thrust; i++)
        {
            float t = (time * 2 + .271f * i) % 1;
            int wakeX = x - direction * (width - 18 + (int)(120 * t));
            int spray = (int)((8 + i % 6 * 4) * MathF.Sin(t * MathHelper.Pi));
            block(wakeX, y - spray, 4 + i % 5, 3, White * (1 - t));
        }
        for (int i = 0; i < 16; i++)
        {
            int offset = (int)((time * (10 + 85 * look.Thrust) + i * 43) % 230);
            block(x + direction * (101 - offset), y + (i % 4) * 3, 7 + i, 2, Glow * .8f);
        }
    }
}
