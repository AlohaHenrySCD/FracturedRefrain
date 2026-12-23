using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode;

internal static class TicketOverlay
{
    // A quarter turn moves each punch to a fresh cell. Each row has one
    // window, so the page always reads from top to bottom.
    private static readonly int[,] Columns =
    {
        { 1, 2, 3, 0 },
        { 0, 3, 2, 1 },
        { 3, 0, 1, 2 },
        { 2, 1, 0, 3 }
    };

    private static bool DeskNearby(Player player)
    {
        Point at = player.Center.ToTileCoordinates();
        for (int y = at.Y - 7; y <= at.Y + 7; y++)
        for (int x = at.X - 7; x <= at.X + 7; x++)
        {
            if (!WorldGen.InWorld(x, y, 5)) continue;
            Tile tile = Main.tile[x, y];
            if (tile.HasTile && Expedition.IsDesk(tile.TileType) && Expedition.InReach(player, x, y))
                return true;
        }
        return false;
    }

    private static string Text(string key) => Language.GetTextValue(Expedition.Prefix + "Puzzle." + key);

    internal static void Draw(Player player, Vector2 screen)
    {
        if (player.CCed || player.noItems || !Expedition.CanOverlay(player) || !DeskNearby(player)) return;

        // Re-read the shared solution even if a teammate solved it while we
        // were looking at the wrong side. Local alignment only reveals scraps.
        bool read = Expedition.Has(Record.Message);
        int stamp = TicketPuzzle.Stamp;
        int rotation = read ? stamp : TicketPuzzle.Rotation;
        int offset = (rotation - stamp + 4) % 4;
        var batch = Main.spriteBatch;
        var font = FontAssets.MouseText.Value;
        Color paper = new(255, 242, 205), ink = new(58, 42, 36), red = new(144, 45, 31);
        Color faded = new(180, 116, 83), blue = new(32, 85, 101);

        // Dock below the play area. If the camera has reached the bottom of
        // the world the player can be below centre, so use the opposite side.
        Vector2 avatar = Vector2.Transform(player.Center - Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix) / Main.UIScale;
        float scale = Math.Min(1f, Math.Min((screen.X - 32) / 480, (screen.Y * .5f - 64) / 232));
        Vector2 origin = new(screen.X - 16 - 480 * scale, screen.Y - 16 - 232 * scale);
        if (avatar.Y > origin.Y - 48 && avatar.X > origin.X - 36)
            origin.Y = 16;
        Vector2 At(float x, float y) => origin + new Vector2(x, y) * scale;
        void Fill(float x, float y, float w, float h, Color color)
        {
            var rect = Utils.CenteredRectangle(At(x, y), new Vector2(w, h) * scale);
            rect.Height = Math.Max(1, rect.Height);
            batch.Draw(TextureAssets.MagicPixel.Value, rect, color);
        }
        void Write(string value, float x, float y, Color color, float width, float size = .86f, float angle = 0)
        {
            Vector2 bounds = font.MeasureString(value);
            float fit = Math.Min(size, width / Math.Max(1, bounds.X));
            // The font includes space below the baseline. Center the ink inside each punch.
            batch.DrawString(font, value, At(x, y), color, angle, bounds * .5f - Vector2.UnitY * 7,
                fit * scale, SpriteEffects.None, 0);
        }

        // The sheet carries a pale impression of the four punches and a
        // date stamp. The darker ticket and its windows turn over the sheet.
        Fill(243, 120, 480, 232, Color.Black * .42f);
        Fill(240, 116, 480, 232, ink);
        Fill(240, 116, 476, 228, paper);
        Fill(117, 118, 210, 210, faded);
        Fill(116, 116, 208, 208, new Color(234, 188, 125));
        Fill(116, 116, 170, 170, new Color(242, 208, 150));
        for (int row = 0; row < 4; row++)
        {
            int y = 56 + row * 40;
            int imprint = 56 + Columns[stamp, row] * 40;
            int hole = 56 + Columns[rotation, row] * 40;
            Fill(116, y + 14, 160, 1, faded);
            Fill(imprint, y, 38, 28, faded);
            Fill(imprint, y, 34, 24, new Color(242, 208, 150));
            Fill(hole, y, 38, 28, offset == 0 ? blue : ink);
            Fill(hole, y + 1, 36, 22, paper);
            string fragment = Text(read ? "Answer" + row : $"Scrap{offset}{row}");
            Write(fragment, hole, y, read ? blue : ink, 34, .78f);
        }
        void Date(int turn, Color color)
        {
            float angle = turn * MathHelper.PiOver2;
            Vector2 pos = new Vector2(-58, -94).RotatedBy(angle);
            Write("1926", 116 + pos.X, 116 + pos.Y, color, 54, .81f, angle);
        }
        Date(stamp, faded);
        Date(rotation, red);

        Texture2D ticket = TextureAssets.Item[ModContent.ItemType<OldAdmission>()].Value;
        batch.Draw(ticket, At(255, 35), null, Color.White, 0, ticket.Size() * .5f,
            32 * scale / ticket.Width, SpriteEffects.None, 0);
        Write(Text("Circus"), 369, 34, red, 180, 1f);
        Write(Text("Seat"), 350, 61, ink, 224);
        Fill(350, 81, 224, 2, faded);
        Write(Text(read ? "Read" : offset == 0 ? "Aligned" : "Match"), 350, 108, blue, 224, .95f);
        Write(Text(read ? "Order" : "Imprint"), 350, 134, ink, 224);
        Fill(350, 156, 224, 1, faded);
        Write(Text(read ? "Admission" : "Turn"), 350, 177, ink, 224);
        Write(Text(read ? "Review" : "Submit"), 350, 203, red, 224);
    }
}
