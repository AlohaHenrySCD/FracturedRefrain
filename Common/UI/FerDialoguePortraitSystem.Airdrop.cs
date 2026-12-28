using System;
using FracturedRefrain.Common.FerAirdrop;
using FracturedRefrain.Content.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;

namespace FracturedRefrain.Common.UI;

public sealed partial class FerDialoguePortraitSystem
{
    private const string DropKeys = "Mods.FracturedRefrain.FerAirdrop.";
    private static readonly int[] Coins = { ItemID.SilverCoin, ItemID.GoldCoin, ItemID.PlatinumCoin };
    private static readonly Color[] CoinColors = { new(199, 222, 241), new(255, 210, 106), new(141, 239, 225) };
    private Fer airdropHost;
    private bool confirmPlatinum;
    private int openingDelay;
    private string receipt;
    private Color receiptColor;
    internal float? DropLaneX { get; private set; }

    internal void OpenAirdrop(NPC npc)
    {
        if (Main.netMode == NetmodeID.Server || Main.LocalPlayer.talkNPC != npc.whoAmI)
            return;
        CloseAirdrop();
        airdropHost = npc.ModNPC as Fer;
        // A double-click on the original dialogue button must never buy a ticket.
        openingDelay = 15;
    }

    private void CloseAirdrop()
    {
        airdropHost = null;
        DropLaneX = null;
        confirmPlatinum = false;
        receipt = null;
    }

    internal void ShowReceipt(int npcIndex, string message, Color color)
    {
        if (airdropHost == null || activeTalkNpcIndex != npcIndex || Main.LocalPlayer.talkNPC != npcIndex)
        {
            Main.NewText(message, color);
            return;
        }
        receipt = message;
        receiptColor = color;
    }

    private void DrawAirdropMenu(int x, int y, int width, int bottom, Point mouse, bool clicked, float alpha)
    {
        var batch = Main.spriteBatch;
        var pixel = TextureAssets.MagicPixel.Value;
        var font = FontAssets.MouseText.Value;
        bool busy = FerTransaction.Busy;
        // The chute passes the portrait, leaving prices and controls readable.
        DropLaneX = Vector2.Transform(new Vector2(Math.Max(40, x - 96), 0),
            Main.UIScaleMatrix * Matrix.Invert(Main.GameViewMatrix.TransformationMatrix)).X;
        int hovered = -1;
        Color gold = CoinColors[1], mint = CoinColors[2];
        static string Text(string key) => Language.GetTextValue(DropKeys + key);

        void Label(string text, int left, int middle, int available, Color color)
        {
            float scale = Math.Min(.9f, available / Math.Max(1, font.MeasureString(text).X));
            Utils.DrawBorderString(batch, text, new Vector2(left, middle + 1), color * alpha, scale, 0, .5f);
        }

        bool Button(int id, Rectangle bounds, string label, Color edge, bool enabled)
        {
            bool over = enabled && bounds.Contains(mouse);
            if (over)
                hovered = id;
            DrawVintageCapsuleButton(batch, pixel, font, bounds, label, new Color(24, 36, 58),
                new Color(40, 66, 86), new Color(51, 168, 158), edge, edge, over, over && Main.mouseLeft,
                enabled ? alpha : alpha * .54f);
            return over && clicked;
        }

        int action = -1;
        for (int i = 0; i < Coins.Length; i++)
        {
            Rectangle row = new(x, y + 40 * i, width, 35);
            bool enabled = !busy && !confirmPlatinum && openingDelay == 0;
            Color tint = CoinColors[i];
            if (Button(i, row, string.Empty, tint, enabled))
                action = i;
            if (!enabled && !(confirmPlatinum && i == 2))
                tint *= .62f;
            Main.instance.LoadItem(Coins[i]);
            var coin = TextureAssets.Item[Coins[i]].Value;
            int mid = row.Center.Y;
            batch.Draw(coin, new Rectangle(x + 10, mid - 9, 18, 18), Color.White * alpha);
            int split = Math.Min(130, width / 3);
            Label(Text("Price" + i), x + 36, mid, split - 42, tint);
            batch.Draw(pixel, new Rectangle(x + split, mid - 9, 1, 18), new Rectangle(0, 0, 1, 1), tint * (.45f * alpha));
            Label(Text("Offer" + i), x + split + 11, mid, width - split - 18, tint);
        }

        Label(Text("Wallet"), x, y + 131, width, CoinColors[0]);
        Label(confirmPlatinum ? Text("ConfirmHint") : busy ? Text("Pending") : receipt ?? Text("Intro"),
            x, y + 156, width, confirmPlatinum ? gold : busy || receipt == null ? mint : receiptColor);

        int backWidth = confirmPlatinum ? (width - ButtonGap) / 2 : width;
        if (Button(3, new Rectangle(x, bottom, backWidth, ButtonHeight),
            Text(confirmPlatinum ? "Cancel" : "Back"), mint, true))
            action = 3;
        if (confirmPlatinum && Button(4, new Rectangle(x + width - backWidth, bottom, backWidth, ButtonHeight),
            Text("Confirm"), gold, !busy))
            action = 4;

        if (hovered >= 0 && hovered != lastHoveredButton)
            SoundEngine.PlaySound(SoundID.MenuTick);
        lastHoveredButton = hovered;
        if (action < 0)
            return;
        Main.mouseLeftRelease = false;
        SoundEngine.PlaySound(SoundID.MenuTick);
        if (action == 3)
        {
            if (!confirmPlatinum)
                CloseAirdrop();
            confirmPlatinum = false;
        }
        else if (action == 2)
            confirmPlatinum = true;
        else
        {
            confirmPlatinum = false;
            openingDelay = 30;
            FerTransaction.Request(activeTalkNpcIndex, (byte)(action == 4 ? 2 : action));
        }
    }
}
