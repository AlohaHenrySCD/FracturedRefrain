using System;
using System.Collections.Generic;
using System.Threading;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems.SkyAi.GlitchKing;
using FracturedRefrain.Content.Items.Accessories;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Items;

public sealed class GlitchCurseGlobalItem : GlobalItem
{
    private const string Glyphs = "0123456789ABCDEF!?%#@$+*-_=/";
    internal static bool CanBeCursed(Item item) => item.ModItem is not LucidSnapshotCase;

    private static bool Masked(Item item) => Main.netMode != NetmodeID.Server && !Main.gameMenu && CanBeCursed(item) &&
        SkyAiGlitchPlayer.Current is { GlitchCurseActive: true } current && current.Player == Main.LocalPlayer;

    // Allocate before the cursor is cloned into slot 58. Item.Clone copies the ID on moves.
    public override bool InstancePerEntity => true;
    private static long nextId;
    internal readonly long WeaponId = Interlocked.Increment(ref nextId);

    public override bool CanUseItem(Item item, Player player) =>
        SkyAiGlitchPlayer.Current is not { } current || current.Player != player ||
        !CanBeCursed(item) || !current.Locked(WeaponId);

    internal static void DrawMask(int type, SpriteBatch batch, Vector2 center, float size, float angle)
    {
        Texture2D texture = ModContent.Request<Texture2D>("FracturedRefrain/Assets/SkyAi/GlitchItemMask").Value;
        int frame = (type * 13 + (int)(Main.GameUpdateCount / 6)) & 7;
        batch.Draw(texture, center, texture.Frame(1, 8, 0, frame), Color.White, angle,
            new Vector2(16), size / 32, SpriteEffects.None, 0);
    }

    public override bool PreDrawInInventory(Item item, SpriteBatch spriteBatch, Vector2 position, Rectangle frame,
        Color drawColor, Color itemColor, Vector2 origin, float scale)
    {
        if (!Masked(item))
            return true;
        float size = Math.Max(frame.Width, frame.Height) * scale;
        DrawMask(item.type, spriteBatch, position, size, 0);
        if (SkyAiGlitchPlayer.Current.Locked(WeaponId))
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            float length = Math.Max(24 * Main.inventoryScale, size) * 1.15f;
            void Slash(float width, Color color) => spriteBatch.Draw(pixel, position, new Rectangle(0, 0, 1, 1),
                color, -MathHelper.PiOver4, new Vector2(.5f), new Vector2(length, width), SpriteEffects.None, 0);
            Slash(7, Color.Black);
            Slash(4, new Color(255, 32, 56));
        }
        return false;
    }

    public override bool PreDrawInWorld(Item item, SpriteBatch spriteBatch, Color lightColor, Color alphaColor,
        ref float rotation, ref float scale, int whoAmI)
    {
        if (!Masked(item))
            return true;
        DrawMask(item.type, spriteBatch, item.Center - Main.screenPosition, 32 * scale, rotation);
        return false;
    }

    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (!Masked(item))
            return;
        uint tick = Main.GameUpdateCount / 12;
        for (int row = 0; row < tooltips.Count; row++)
        {
            TooltipLine line = tooltips[row];
            int length = Math.Clamp(line.Text?.Length ?? 0, 6, 52);
            uint seed = unchecked((uint)(item.type * 65537 + row * 131 + 17));
            line.Text = string.Create(length, (seed, tick), static (chars, state) =>
            {
                uint value = state.seed;
                for (int i = 0; i < chars.Length; i++)
                {
                    value = unchecked(value * 1664525 + 1013904223);
                    uint glyph = (value >> 12) + ((i + state.tick) % 5 == 0 ? state.tick : 0);
                    chars[i] = Glyphs[(int)(glyph % Glyphs.Length)];
                }
            });
        }
        if (SkyAiGlitchPlayer.Current.Locked(WeaponId))
            tooltips.Add(new TooltipLine(Mod, "Ejected", GlitchCurseSystem.Text("WeaponLocked",
                "Ejected! Retrieve it at the altar.", "已弹出！请到祭坛拾回。")) { OverrideColor = Color.OrangeRed });
    }
}
