using System;
using System.Collections.Generic;
using System.Text;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace FracturedRefrain.Common.UI;

[Autoload(Side = ModSide.Client)]
public sealed class FerDialoguePortraitSystem : ModSystem
{
    private const int DefaultPanelWidth = 668;
    private const int MinNarrowPanelWidth = 460;
    private const int MinPanelHeight = 232;
    private const int PanelBaseTop = 96;
    private const float SlideInDistance = 14f;

    private const int PadX = 18;
    private const int PadY = 18;
    private const int DefaultPortraitWidth = 148;
    private const int DefaultPortraitHeight = 196;
    private const int CompactPortraitWidth = 116;
    private const int CompactPortraitHeight = 154;
    private const int DividerGap = 26;

    private const int HeaderHeight = 32;
    private const int HeaderBodyGap = 10;
    private const int BodyButtonGap = 14;
    private const int ButtonHeight = 32;
    private const int ButtonGap = 8;

    private const float BodyTextScale = 0.96f;
    private const float BodyLineHeight = 25f;
    private const float TypewriterCharsPerTick = 3.0f;

    private readonly struct WrappedLine
    {
        public string Text { get; }
        public bool IsBarnaby { get; }

        public WrappedLine(string text, bool isBarnaby)
        {
            Text = text;
            IsBarnaby = isBarnaby;
        }
    }

    private Asset<Texture2D> normalPortrait;
    private Asset<Texture2D> shimmerPortrait;

    private float openProgress;
    private bool lastWasShimmer;
    private bool isTalking;
    private int activeTalkNpcIndex = -1;

    private string cachedFullText = string.Empty;
    private string lastRenderedText = string.Empty;
    private float visibleCharCount;
    private bool leftMouseWasDown;
    private int lastHoveredButton = -1;
    private bool showRehearsal;

    private string cachedWrapSource = string.Empty;
    private float cachedWrapWidth = -1f;
    private readonly List<WrappedLine> cachedWrappedLines = new();

    public override void Load()
    {
        if (!Main.dedServ)
        {
            normalPortrait = ModContent.Request<Texture2D>("FracturedRefrain/Assets/UI/FerPortrait");
            shimmerPortrait = ModContent.Request<Texture2D>("FracturedRefrain/Assets/UI/FerPortrait_Shimmer");
        }
    }

    public override void Unload()
    {
        normalPortrait = null;
        shimmerPortrait = null;
        ResetState();
    }

    public override void OnWorldUnload()
    {
        ResetState();
    }

    private void ResetState()
    {
        openProgress = 0f;
        lastWasShimmer = false;
        isTalking = false;
        activeTalkNpcIndex = -1;
        cachedFullText = string.Empty;
        lastRenderedText = string.Empty;
        visibleCharCount = 0f;
        leftMouseWasDown = false;
        lastHoveredButton = -1;
        cachedWrapSource = string.Empty;
        cachedWrapWidth = -1f;
        cachedWrappedLines.Clear();
    }

    private void ResetTypewriter(string text)
    {
        string normalized = text ?? string.Empty;
        cachedFullText = normalized;
        lastRenderedText = normalized;
        visibleCharCount = 0f;
    }

    public override void UpdateUI(GameTime gameTime)
    {
        // UpdateUI and InterfaceScaleType.UI both operate in UI pixel coordinates; never divide by Main.UIScale.
        Player player = Main.LocalPlayer;
        int talkIdx = player is not null ? player.talkNPC : -1;
        int ferType = ModContent.NPCType<Fer>();

        bool talking = !Main.dedServ
            && !Main.gameMenu
            && !Main.mapFullscreen
            && !Main.playerInventory
            && !Main.inFancyUI
            && !Main.editSign
            && !Main.editChest
            && Main.npcShop == 0
            && talkIdx >= 0
            && talkIdx < Main.maxNPCs
            && Main.npc[talkIdx].active
            && Main.npc[talkIdx].type == ferType;

        bool justStarted = talking && (!isTalking || activeTalkNpcIndex != talkIdx);
        isTalking = talking;

        if (talking)
        {
            activeTalkNpcIndex = talkIdx;
            showRehearsal = RehearsalSystem.Available(Main.npc[talkIdx]);
            lastWasShimmer = Main.npc[talkIdx].IsShimmerVariant;
            openProgress = MathHelper.Clamp(openProgress + 0.11f, 0f, 1f);

            string currentText = Main.npcChatText ?? string.Empty;
            if (justStarted || !string.Equals(currentText, cachedFullText, StringComparison.Ordinal))
            {
                ResetTypewriter(currentText);
            }
            else if (visibleCharCount < cachedFullText.Length)
            {
                visibleCharCount = MathF.Min(cachedFullText.Length, visibleCharCount + TypewriterCharsPerTick);
            }
        }
        else
        {
            activeTalkNpcIndex = -1;
            lastHoveredButton = -1;

            // Yield immediately when switching to another NPC, opening shop/inventory, or viewing fullscreen map.
            bool talkingToOtherNpc = talkIdx >= 0
                && talkIdx < Main.maxNPCs
                && Main.npc[talkIdx].active
                && Main.npc[talkIdx].type != ferType;

            if (talkingToOtherNpc || Main.playerInventory || Main.npcShop != 0 || Main.mapFullscreen)
            {
                openProgress = 0f;
            }
            else
            {
                openProgress = MathHelper.Clamp(openProgress - 0.16f, 0f, 1f);
            }

            if (openProgress <= 0.01f)
            {
                cachedFullText = string.Empty;
                lastRenderedText = string.Empty;
                visibleCharCount = 0f;
                leftMouseWasDown = Main.mouseLeft;
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int dialogIndex = layers.FindIndex(layer => layer.Name == "Vanilla: NPC / Sign Dialog");
        Asset<Texture2D> activePortrait = lastWasShimmer ? shimmerPortrait : normalPortrait;
        bool portraitReady = activePortrait is { IsLoaded: true };

        if (isTalking && portraitReady && dialogIndex >= 0)
        {
            layers[dialogIndex].Active = false;
        }

        if (openProgress <= 0.01f || !portraitReady)
        {
            return;
        }

        int insertIndex = dialogIndex >= 0
            ? (isTalking ? dialogIndex : dialogIndex + 1)
            : layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");

        layers.Insert(
            insertIndex < 0 ? layers.Count : insertIndex,
            new LegacyGameInterfaceLayer("FracturedRefrain: Fer Dialogue Panel", DrawDialoguePanel, InterfaceScaleType.UI));
    }

    private bool DrawDialoguePanel()
    {
        Asset<Texture2D> portraitAsset = lastWasShimmer ? shimmerPortrait : normalPortrait;
        if (portraitAsset is null || !portraitAsset.IsLoaded)
        {
            return true;
        }

        SpriteBatch spriteBatch = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D portrait = portraitAsset.Value;
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        float ease = 1f - MathF.Pow(1f - openProgress, 3f);
        float pulse = 0.5f + 0.5f * MathF.Sin((float)Main.GameUpdateCount * 0.055f);

        int panelWidth = Main.screenWidth < 700
            ? Math.Max(MinNarrowPanelWidth, Main.screenWidth - 28)
            : DefaultPanelWidth;

        bool compactLayout = panelWidth < 580;
        int portraitWidth = compactLayout ? CompactPortraitWidth : DefaultPortraitWidth;
        int portraitHeight = compactLayout ? CompactPortraitHeight : DefaultPortraitHeight;
        int dividerGap = compactLayout ? 18 : DividerGap;

        int rightContentWidth = Math.Max(180, panelWidth - PadX * 2 - portraitWidth - dividerGap);
        float wrapMaxWidth = Math.Max(140f, rightContentWidth - 8f);

        string displayText = isTalking ? (Main.npcChatText ?? string.Empty) : lastRenderedText;
        EnsureWrappedLines(font, displayText, wrapMaxWidth);

        int lineCount = Math.Max(1, cachedWrappedLines.Count);
        int bodyAreaHeight = (int)MathF.Ceiling(lineCount * BodyLineHeight) + 4;
        int extraRow = showRehearsal ? ButtonHeight + ButtonGap : 0;
        int rightNeededHeight = HeaderHeight + HeaderBodyGap + bodyAreaHeight + BodyButtonGap + ButtonHeight + extraRow;
        int minHeight = compactLayout ? Math.Max(194, portraitHeight + PadY * 2) : MinPanelHeight;
        int panelHeight = Math.Max(minHeight, rightNeededHeight + PadY * 2);

        int panelX = (Main.screenWidth - panelWidth) / 2;
        int targetY = Math.Min(PanelBaseTop, Math.Max(16, Main.screenHeight - panelHeight - 16));
        int panelY = targetY + (int)MathF.Round((1f - ease) * SlideInDistance);

        Rectangle panelRect = new(panelX, panelY, panelWidth, panelHeight);

        int portraitX = panelRect.X + PadX;
        int portraitY = panelRect.Y + (panelRect.Height - portraitHeight) / 2;
        Rectangle portraitRect = new(portraitX, portraitY, portraitWidth, portraitHeight);

        int dividerX = portraitRect.Right + dividerGap / 2;
        int rightX = portraitRect.Right + dividerGap;
        int headerY = panelRect.Y + PadY;
        int bodyTopY = headerY + HeaderHeight + HeaderBodyGap;
        int buttonY = panelRect.Bottom - PadY - ButtonHeight;
        int bodyBottomY = buttonY - BodyButtonGap - extraRow;

        Rectangle bodyInteractRect = new(rightX - 4, bodyTopY - 4, rightContentWidth + 8, Math.Max(20, bodyBottomY - bodyTopY + 8));

        Rectangle[] buttonRects = BuildButtonRects(rightX, buttonY, rightContentWidth, showRehearsal);
        string[] buttonLabels =
        {
            Language.GetTextValue("LegacyInterface.28"),
            Language.GetTextValue("Mods.FracturedRefrain.NPCs.Fer.MysteryBox.Button"),
            Language.GetTextValue("UI.NPCCheckHappiness").Trim(),
            Language.GetTextValue("LegacyInterface.52"),
            Language.GetTextValue("Mods.FracturedRefrain.Rehearsal.Button")
        };

        // Determine hover & click state strictly when actively talking (never during fade-out).
        Point mousePoint = new(Main.mouseX, Main.mouseY);
        bool panelHovered = isTalking && panelRect.Contains(mousePoint);
        int hoveredButton = -1;

        if (panelHovered)
        {
            Main.LocalPlayer.mouseInterface = true;
            for (int i = 0; i < buttonRects.Length; i++)
            {
                if (buttonRects[i].Contains(mousePoint))
                {
                    hoveredButton = i;
                    break;
                }
            }
        }

        if (isTalking && hoveredButton >= 0 && hoveredButton != lastHoveredButton)
        {
            SoundEngine.PlaySound(SoundID.MenuTick);
        }
        lastHoveredButton = hoveredButton;

        bool mouseJustPressed = isTalking && Main.hasFocus && Main.mouseLeft && !leftMouseWasDown;
        bool mouseHeld = isTalking && Main.hasFocus && Main.mouseLeft;

        // Palette selection: Normal (peacock teal + warm gold) vs Shimmer (dream violet + ice blue).
        Color bgBase;
        Color outerBorderColor;
        Color innerBorderColor;
        Color accentColor;
        Color ambientTint;
        Color titleColor;
        Color bodyTextColor;
        Color barnabyTextColor;
        Color btnFillBase;
        Color btnFillHover;

        if (lastWasShimmer)
        {
            Color dreamViolet = new(185, 158, 255); // #B99EFF
            Color iceBlue = new(136, 208, 245);     // #88D0F5
            bgBase = new Color(26, 23, 50);         // #1A1732
            outerBorderColor = Color.Lerp(dreamViolet, iceBlue, 0.34f * pulse);
            innerBorderColor = Color.Lerp(iceBlue, dreamViolet, 0.36f * (1f - pulse));
            accentColor = Color.Lerp(iceBlue, Color.White, 0.28f + 0.22f * pulse);
            ambientTint = Color.Lerp(dreamViolet, iceBlue, pulse);
            titleColor = new Color(232, 222, 255);  // #E8DEFF
            bodyTextColor = new Color(238, 240, 255);
            barnabyTextColor = new Color(196, 194, 232);
            btnFillBase = new Color(34, 30, 66);
            btnFillHover = new Color(62, 54, 114);
        }
        else
        {
            Color peacockTeal = new(51, 168, 158);  // #33A89E
            Color warmGold = new(226, 190, 114);    // #E2BE72
            bgBase = new Color(18, 26, 43);         // #121A2B
            outerBorderColor = Color.Lerp(peacockTeal, new Color(76, 196, 184), 0.22f * pulse);
            innerBorderColor = Color.Lerp(warmGold, new Color(246, 219, 152), 0.24f * pulse);
            accentColor = Color.Lerp(warmGold, Color.White, 0.20f + 0.16f * pulse);
            ambientTint = peacockTeal;
            titleColor = new Color(244, 213, 141);  // #F4D58D
            bodyTextColor = new Color(245, 242, 234);
            barnabyTextColor = new Color(196, 212, 226);
            btnFillBase = new Color(24, 36, 58);
            btnFillHover = new Color(40, 66, 86);
        }

        // 1. Soft multi-layer drop shadow under the unified panel
        spriteBatch.Draw(pixel, new Rectangle(panelRect.X + 4, panelRect.Y + 6, panelRect.Width + 6, panelRect.Height + 6), Color.Black * (0.18f * ease));
        spriteBatch.Draw(pixel, new Rectangle(panelRect.X + 3, panelRect.Y + 5, panelRect.Width + 2, panelRect.Height + 2), Color.Black * (0.36f * ease));

        // 2. Unified deep-navy / dream-violet translucent backdrop with subtle top sheen & bottom vignette
        spriteBatch.Draw(pixel, panelRect, bgBase * (0.93f * ease));
        Rectangle topSheen = new(panelRect.X + 4, panelRect.Y + 4, panelRect.Width - 8, Math.Min(42, panelRect.Height / 4));
        spriteBatch.Draw(pixel, topSheen, ambientTint * ((0.06f + 0.025f * pulse) * ease));
        Rectangle bottomShade = new(panelRect.X + 4, panelRect.Bottom - 36, panelRect.Width - 8, 32);
        spriteBatch.Draw(pixel, bottomShade, Color.Black * (0.16f * ease));

        // 3. Unified double-layer ornate border + corner filigree + top/bottom crest
        Rectangle outerDarkEdge = new(panelRect.X - 1, panelRect.Y - 1, panelRect.Width + 2, panelRect.Height + 2);
        DrawRectBorder(spriteBatch, pixel, outerDarkEdge, 1, new Color(8, 12, 20) * (0.92f * ease));
        DrawRectBorder(spriteBatch, pixel, panelRect, 2, outerBorderColor * (0.95f * ease));

        Rectangle innerLineRect = new(panelRect.X + 4, panelRect.Y + 4, panelRect.Width - 8, panelRect.Height - 8);
        DrawRectBorder(spriteBatch, pixel, innerLineRect, 1, innerBorderColor * (0.82f * ease));

        DrawCornerFiligree(spriteBatch, pixel, panelRect, accentColor * (0.96f * ease));
        DrawTopCenterCrest(spriteBatch, pixel, panelRect, accentColor * (0.95f * ease), innerBorderColor * (0.70f * ease));
        DrawBottomCenterAccent(spriteBatch, pixel, panelRect, innerBorderColor * (0.65f * ease));

        // 4. Left embedded portrait alcove (with subtle starlight glow and 1px gentle breath)
        spriteBatch.Draw(pixel, portraitRect, new Color(9, 13, 22) * (0.86f * ease));
        Rectangle portraitTopGlow = new(portraitRect.X + 1, portraitRect.Y + 1, portraitRect.Width - 2, portraitRect.Height / 3);
        spriteBatch.Draw(pixel, portraitTopGlow, ambientTint * ((0.11f + 0.045f * pulse) * ease));
        Rectangle portraitMidGlow = new(portraitRect.X + 1, portraitRect.Y + portraitRect.Height / 3, portraitRect.Width - 2, portraitRect.Height / 3);
        spriteBatch.Draw(pixel, portraitMidGlow, accentColor * ((0.035f + 0.02f * pulse) * ease));

        int breathOffsetY = (int)MathF.Round(MathF.Sin((float)Main.GameUpdateCount * 0.045f) * 1.0f);
        Rectangle portraitArtRect = new(
            portraitRect.X + 1,
            portraitRect.Y + 1 + breathOffsetY,
            portraitRect.Width - 2,
            portraitRect.Height - 2);
        spriteBatch.Draw(portrait, portraitArtRect, Color.White * ease);

        DrawRectBorder(spriteBatch, pixel, portraitRect, 1, innerBorderColor * (0.78f * ease));
        DrawMicroCornerDots(spriteBatch, pixel, portraitRect, accentColor * (0.92f * ease));

        // 5. Center vertical fading ornamental divider
        DrawVerticalFadeDivider(
            spriteBatch,
            pixel,
            dividerX,
            panelRect.Y + 18,
            panelRect.Height - 36,
            innerBorderColor * (0.75f * ease),
            accentColor * (0.95f * ease));

        // 6. Right top speaker header & horizontal gradient underline
        string titleKey = lastWasShimmer
            ? "Mods.FracturedRefrain.NPCs.Fer.Portrait.ShimmerTitle"
            : "Mods.FracturedRefrain.NPCs.Fer.Portrait.NormalTitle";
        string speakerTitle = Language.GetTextValue(titleKey);

        Vector2 titlePos = new(rightX, headerY + 1f);
        const float titleScale = 1.06f;
        Utils.DrawBorderString(spriteBatch, speakerTitle, titlePos, titleColor * ease, titleScale);

        if (lastWasShimmer)
        {
            Vector2 titleMeasure = font.MeasureString(speakerTitle) * titleScale;
            int gemX = rightX + (int)MathF.Ceiling(titleMeasure.X) + 10;
            int gemY = headerY + 13;
            DrawSmallDiamond(spriteBatch, pixel, gemX, gemY, 3, accentColor * ((0.75f + 0.25f * pulse) * ease));
        }

        int underlineY = headerY + HeaderHeight - 4;
        DrawHorizontalFadeRule(
            spriteBatch,
            pixel,
            rightX,
            underlineY,
            rightContentWidth,
            innerBorderColor * (0.86f * ease),
            accentColor * (0.95f * ease));

        // 7. Right middle body text with smooth typewriter reveal (zero-jitter wrapped lines)
        int totalVisibleBudget = isTalking
            ? (int)MathF.Floor(visibleCharCount)
            : int.MaxValue;

        int remainingChars = totalVisibleBudget;
        float lineY = bodyTopY;

        for (int i = 0; i < cachedWrappedLines.Count; i++)
        {
            if (remainingChars <= 0)
            {
                break;
            }

            WrappedLine line = cachedWrappedLines[i];
            if (line.Text.Length == 0)
            {
                lineY += BodyLineHeight * 0.65f;
                continue;
            }

            string drawSegment;
            if (remainingChars >= line.Text.Length)
            {
                drawSegment = line.Text;
                remainingChars -= line.Text.Length;
            }
            else
            {
                drawSegment = line.Text.Substring(0, remainingChars);
                remainingChars = 0;
            }

            Color lineColor = (line.IsBarnaby ? barnabyTextColor : bodyTextColor) * ease;
            ChatManager.DrawColorCodedStringWithShadow(
                spriteBatch,
                font,
                drawSegment,
                new Vector2(rightX, lineY),
                lineColor,
                0f,
                Vector2.Zero,
                new Vector2(BodyTextScale),
                -1f,
                1.5f);

            lineY += BodyLineHeight;
        }

        // 8. Right bottom integrated vintage capsule button bar
        for (int i = 0; i < buttonRects.Length; i++)
        {
            bool isBtnHovered = hoveredButton == i;
            bool isBtnPressed = isBtnHovered && mouseHeld;

            DrawVintageCapsuleButton(
                spriteBatch,
                pixel,
                font,
                buttonRects[i],
                buttonLabels[i],
                btnFillBase,
                btnFillHover,
                outerBorderColor,
                innerBorderColor,
                accentColor,
                isBtnHovered,
                isBtnPressed,
                ease);
        }

        // 9. Handle clicks (strict edge trigger +防连点)
        if (mouseJustPressed)
        {
            if (hoveredButton >= 0)
            {
                Main.mouseLeftRelease = false;
                leftMouseWasDown = true;
                ExecuteButtonAction(hoveredButton);
                return true;
            }

            if (bodyInteractRect.Contains(mousePoint) && visibleCharCount < cachedFullText.Length)
            {
                Main.mouseLeftRelease = false;
                leftMouseWasDown = true;
                visibleCharCount = cachedFullText.Length;
                SoundEngine.PlaySound(SoundID.MenuTick);
                return true;
            }
        }

        leftMouseWasDown = Main.mouseLeft;
        return true;
    }

    private void ExecuteButtonAction(int buttonIndex)
    {
        if (activeTalkNpcIndex < 0 || activeTalkNpcIndex >= Main.maxNPCs)
        {
            return;
        }

        NPC npc = Main.npc[activeTalkNpcIndex];
        if (!npc.active || npc.type != ModContent.NPCType<Fer>())
        {
            return;
        }

        switch (buttonIndex)
        {
            case 0: // Shop (tML 1.4.4 allocates Main.instance.shop with length 2; mod shops always use index 1)
                Main.LocalPlayer.currentShoppingSettings = Main.ShopHelper.GetShoppingSettings(Main.LocalPlayer, npc);
                Main.LocalPlayer.chest = -1;
                Main.InGuideCraftMenu = false;
                Main.playerInventory = true;
                Main.stackSplit = 9999;
                Main.npcChatText = string.Empty;
                Main.npcChatCornerItem = 0;
                Main.SetNPCShopIndex(1);
                Main.instance.shop[Main.npcShop].SetupShop(NPCShopDatabase.GetShopName(npc.type, Fer.ShopName), npc);
                openProgress = 0f;
                isTalking = false;
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;

            case 1: // Airdrop Gacha (secondary chat button)
                if (npc.ModNPC is Fer ferNpc)
                {
                    ferNpc.TriggerSecondaryChatButton();
                    ResetTypewriter(Main.npcChatText);
                }
                break;

            case 2: // Happiness
                ShoppingSettings settings = Main.ShopHelper.GetShoppingSettings(Main.LocalPlayer, npc);
                Main.LocalPlayer.currentShoppingSettings = settings;
                Main.npcChatText = settings.HappinessReport ?? string.Empty;
                ResetTypewriter(Main.npcChatText);
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;

            case 3: // Close
                Main.CloseNPCChatOrSign();
                SoundEngine.PlaySound(SoundID.MenuClose);
                break;

            case 4 when RehearsalSystem.Available(npc):
                RehearsalPackets.Join(npc);
                Main.CloseNPCChatOrSign();
                SoundEngine.PlaySound(SoundID.MenuTick);
                break;
        }
    }

    private static Rectangle[] BuildButtonRects(int startX, int topY, int totalWidth, bool rehearsal)
    {
        const int count = 4;
        int usableWidth = totalWidth - ButtonGap * (count - 1);
        int baseWidth = usableWidth / count;
        int remainder = usableWidth % count;

        Rectangle[] rects = new Rectangle[rehearsal ? count + 1 : count];
        if (rehearsal)
            rects[count] = new Rectangle(startX, topY - ButtonHeight - ButtonGap, totalWidth, ButtonHeight);
        int currentX = startX;
        for (int i = 0; i < count; i++)
        {
            int width = baseWidth + (i < remainder ? 1 : 0);
            rects[i] = new Rectangle(currentX, topY, width, ButtonHeight);
            currentX += width + ButtonGap;
        }

        return rects;
    }

    private void EnsureWrappedLines(DynamicSpriteFont font, string text, float maxWidth)
    {
        string safeText = text ?? string.Empty;
        if (string.Equals(safeText, cachedWrapSource, StringComparison.Ordinal) && MathF.Abs(maxWidth - cachedWrapWidth) < 0.5f)
        {
            return;
        }

        cachedWrapSource = safeText;
        cachedWrapWidth = maxWidth;
        cachedWrappedLines.Clear();

        if (safeText.Length == 0)
        {
            cachedWrappedLines.Add(new WrappedLine(string.Empty, false));
            return;
        }

        string normalized = safeText.Replace("\r\n", "\n").Replace('\r', '\n');
        string[] paragraphs = normalized.Split('\n');

        foreach (string paragraph in paragraphs)
        {
            if (paragraph.Length == 0)
            {
                cachedWrappedLines.Add(new WrappedLine(string.Empty, false));
                continue;
            }

            bool isBarnabyParagraph = paragraph.StartsWith("（巴纳比", StringComparison.Ordinal)
                || paragraph.StartsWith("(Mr. Barnaby", StringComparison.Ordinal);

            WrapParagraph(font, paragraph, maxWidth, isBarnabyParagraph, cachedWrappedLines);
        }
    }

    private static void WrapParagraph(
        DynamicSpriteFont font,
        string paragraph,
        float maxWidth,
        bool isBarnaby,
        List<WrappedLine> output)
    {
        List<string> tokens = TokenizeMixedText(paragraph);
        StringBuilder current = new();

        for (int i = 0; i < tokens.Count; i++)
        {
            string token = tokens[i];
            if (current.Length == 0 && token == " ")
            {
                continue;
            }

            string candidate = current.Length == 0 ? token : current.ToString() + token;
            if (MeasureTextWidth(font, candidate, BodyTextScale) <= maxWidth)
            {
                current.Append(token);
                continue;
            }

            if (current.Length > 0)
            {
                output.Add(new WrappedLine(current.ToString().TrimEnd(' '), isBarnaby));
                current.Clear();
            }

            if (token == " ")
            {
                continue;
            }

            if (MeasureTextWidth(font, token, BodyTextScale) <= maxWidth)
            {
                current.Append(token);
                continue;
            }

            // Fallback: split overlong unbroken ASCII word character-by-character so it never overflows.
            for (int c = 0; c < token.Length; c++)
            {
                string ch = token[c].ToString();
                string charCandidate = current.Length == 0 ? ch : current.ToString() + ch;
                if (current.Length > 0 && MeasureTextWidth(font, charCandidate, BodyTextScale) > maxWidth)
                {
                    output.Add(new WrappedLine(current.ToString(), isBarnaby));
                    current.Clear();
                }

                current.Append(ch);
            }
        }

        if (current.Length > 0)
        {
            output.Add(new WrappedLine(current.ToString().TrimEnd(' '), isBarnaby));
        }
    }

    private static List<string> TokenizeMixedText(string paragraph)
    {
        List<string> tokens = new();
        int i = 0;
        while (i < paragraph.Length)
        {
            char ch = paragraph[i];
            if (ch == ' ' || ch == '\t')
            {
                tokens.Add(" ");
                while (i < paragraph.Length && (paragraph[i] == ' ' || paragraph[i] == '\t'))
                {
                    i++;
                }
                continue;
            }

            if (IsAsciiWordChar(ch))
            {
                int start = i;
                while (i < paragraph.Length && IsAsciiWordChar(paragraph[i]))
                {
                    i++;
                }
                tokens.Add(paragraph.Substring(start, i - start));
                continue;
            }

            tokens.Add(ch.ToString());
            i++;
        }

        return tokens;
    }

    private static bool IsAsciiWordChar(char ch)
    {
        return (ch >= 'a' && ch <= 'z')
            || (ch >= 'A' && ch <= 'Z')
            || (ch >= '0' && ch <= '9')
            || ch == '\''
            || ch == '-'
            || ch == '_';
    }

    private static float MeasureTextWidth(DynamicSpriteFont font, string text, float scale)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0f;
        }

        return font.MeasureString(text).X * scale;
    }

    private static void DrawVintageCapsuleButton(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        DynamicSpriteFont font,
        Rectangle rect,
        string label,
        Color fillBase,
        Color fillHover,
        Color outerBorder,
        Color innerBorder,
        Color accentColor,
        bool hovered,
        bool pressed,
        float ease)
    {
        Rectangle drawRect = pressed
            ? new Rectangle(rect.X, rect.Y + 1, rect.Width, rect.Height - 1)
            : rect;

        // Chamfered capsule body (1px cropped corners for refined retro silhouette)
        Color bodyColor = hovered
            ? (pressed ? Color.Lerp(fillHover, Color.Black, 0.18f) : fillHover)
            : fillBase;

        spriteBatch.Draw(pixel, new Rectangle(drawRect.X + 1, drawRect.Y, drawRect.Width - 2, drawRect.Height), bodyColor * (0.92f * ease));
        spriteBatch.Draw(pixel, new Rectangle(drawRect.X, drawRect.Y + 1, drawRect.Width, drawRect.Height - 2), bodyColor * (0.92f * ease));

        // Top subtle inner sheen
        Color sheenColor = hovered ? accentColor * (0.24f * ease) : Color.White * (0.06f * ease);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.X + 3, drawRect.Y + 1, drawRect.Width - 6, 1), sheenColor);

        // Border lines (chamfered)
        Color borderColor = hovered
            ? Color.Lerp(innerBorder, Color.White, 0.25f)
            : Color.Lerp(outerBorder, innerBorder, 0.35f);
        float borderAlpha = hovered ? 0.98f * ease : 0.72f * ease;

        spriteBatch.Draw(pixel, new Rectangle(drawRect.X + 2, drawRect.Y, drawRect.Width - 4, 1), borderColor * borderAlpha);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.X + 2, drawRect.Bottom - 1, drawRect.Width - 4, 1), borderColor * borderAlpha);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.X, drawRect.Y + 2, 1, drawRect.Height - 4), borderColor * borderAlpha);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.Right - 1, drawRect.Y + 2, 1, drawRect.Height - 4), borderColor * borderAlpha);

        // Corner bevel pixels
        Color cornerColor = (hovered ? accentColor : innerBorder) * (hovered ? 0.96f * ease : 0.68f * ease);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.X + 1, drawRect.Y + 1, 1, 1), cornerColor);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.Right - 2, drawRect.Y + 1, 1, 1), cornerColor);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.X + 1, drawRect.Bottom - 2, 1, 1), cornerColor);
        spriteBatch.Draw(pixel, new Rectangle(drawRect.Right - 2, drawRect.Bottom - 2, 1, 1), cornerColor);

        // Centered label with automatic width clamping
        Vector2 textSize = font.MeasureString(label);
        float maxTextWidth = Math.Max(20f, drawRect.Width - 12f);
        float textScale = textSize.X > 0f ? MathF.Min(0.86f, maxTextWidth / textSize.X) : 0.86f;
        Color textColor = hovered ? Color.Lerp(accentColor, Color.White, 0.35f) : new Color(238, 236, 228);

        Utils.DrawBorderString(
            spriteBatch,
            label,
            new Vector2(drawRect.Center.X, drawRect.Center.Y + 1f),
            textColor * ease,
            textScale,
            0.5f,
            0.5f);
    }

    private static void DrawRectBorder(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rect, int thickness, Color color)
    {
        if (rect.Width <= 0 || rect.Height <= 0 || thickness <= 0)
        {
            return;
        }

        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, rect.Width, thickness), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, thickness, rect.Height), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), color);
    }

    private static void DrawCornerFiligree(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rect, Color color)
    {
        const int arm = 14;
        const int thick = 2;

        // Top-left
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, arm, thick), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Y, thick, arm), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X + 4, rect.Y + 4, 3, 3), color);

        // Top-right
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - arm, rect.Y, arm, thick), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - thick, rect.Y, thick, arm), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - 7, rect.Y + 4, 3, 3), color);

        // Bottom-left
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - thick, arm, thick), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X, rect.Bottom - arm, thick, arm), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X + 4, rect.Bottom - 7, 3, 3), color);

        // Bottom-right
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - arm, rect.Bottom - thick, arm, thick), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - thick, rect.Bottom - arm, thick, arm), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - 7, rect.Bottom - 7, 3, 3), color);
    }

    private static void DrawTopCenterCrest(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rect, Color accentColor, Color wingColor)
    {
        int cx = rect.Center.X;
        int cy = rect.Y + 2;

        // Delicate fading wings flanking the central diamond clasp
        spriteBatch.Draw(pixel, new Rectangle(cx - 28, cy, 22, 1), wingColor);
        spriteBatch.Draw(pixel, new Rectangle(cx + 7, cy, 22, 1), wingColor);
        spriteBatch.Draw(pixel, new Rectangle(cx - 42, cy, 12, 1), wingColor * 0.45f);
        spriteBatch.Draw(pixel, new Rectangle(cx + 31, cy, 12, 1), wingColor * 0.45f);

        DrawSmallDiamond(spriteBatch, pixel, cx, cy, 3, accentColor);
    }

    private static void DrawBottomCenterAccent(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rect, Color lineColor)
    {
        int cx = rect.Center.X;
        int y = rect.Bottom - 3;
        spriteBatch.Draw(pixel, new Rectangle(cx - 22, y, 44, 1), lineColor);
        spriteBatch.Draw(pixel, new Rectangle(cx - 1, y - 1, 3, 3), lineColor);
    }

    private static void DrawMicroCornerDots(SpriteBatch spriteBatch, Texture2D pixel, Rectangle rect, Color color)
    {
        spriteBatch.Draw(pixel, new Rectangle(rect.X - 1, rect.Y - 1, 2, 2), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - 1, rect.Y - 1, 2, 2), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.X - 1, rect.Bottom - 1, 2, 2), color);
        spriteBatch.Draw(pixel, new Rectangle(rect.Right - 1, rect.Bottom - 1, 2, 2), color);
    }

    private static void DrawVerticalFadeDivider(SpriteBatch spriteBatch, Texture2D pixel, int x, int topY, int height, Color lineColor, Color gemColor)
    {
        if (height <= 12)
        {
            return;
        }

        const int segments = 12;
        float segH = height / (float)segments;
        for (int i = 0; i < segments; i++)
        {
            float t = (i + 0.5f) / segments;
            float fade = MathF.Sin(t * MathF.PI);
            int y0 = topY + (int)MathF.Floor(i * segH);
            int h = Math.Max(1, (int)MathF.Ceiling(segH));
            spriteBatch.Draw(pixel, new Rectangle(x, y0, 1, h), lineColor * (fade * 0.90f));
        }

        DrawSmallDiamond(spriteBatch, pixel, x, topY + height / 2, 2, gemColor);
    }

    private static void DrawHorizontalFadeRule(SpriteBatch spriteBatch, Texture2D pixel, int startX, int y, int width, Color lineColor, Color gemColor)
    {
        if (width <= 16)
        {
            return;
        }

        DrawSmallDiamond(spriteBatch, pixel, startX + 2, y, 2, gemColor);

        int ruleStart = startX + 8;
        int ruleWidth = width - 8;
        const int segments = 10;
        float segW = ruleWidth / (float)segments;
        for (int i = 0; i < segments; i++)
        {
            float fade = 1f - (i / (float)segments) * 0.88f;
            int x0 = ruleStart + (int)MathF.Floor(i * segW);
            int w = Math.Max(1, (int)MathF.Ceiling(segW));
            spriteBatch.Draw(pixel, new Rectangle(x0, y, w, 1), lineColor * fade);
        }
    }

    private static void DrawSmallDiamond(SpriteBatch spriteBatch, Texture2D pixel, int cx, int cy, int radius, Color color)
    {
        for (int dy = -radius; dy <= radius; dy++)
        {
            int span = radius - Math.Abs(dy);
            spriteBatch.Draw(pixel, new Rectangle(cx - span, cy + dy, span * 2 + 1, 1), color);
        }
    }
}
