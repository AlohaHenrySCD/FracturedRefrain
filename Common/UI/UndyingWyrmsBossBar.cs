using System;
using System.Collections.Generic;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.UI.BigProgressBar;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.UI;

public sealed class HiddenWyrmBossBar : ModBossBar
{
    public override bool? ModifyInfo(ref BigProgressBarInfo info, ref float life, ref float lifeMax,
        ref float shield, ref float shieldMax) => false;
}

public sealed class UndyingWyrmsBossBar : ModBossBar
{
    public override bool? ModifyInfo(ref BigProgressBarInfo info, ref float life, ref float lifeMax,
        ref float shield, ref float shieldMax)
    {
        if (Main.npc[info.npcIndexToAimAt] is not { active: true, ModNPC: CinderWyrm boss } || boss.BattleId == 0)
            return false;
        life = lifeMax = shield = shieldMax = 0;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is UndyingWyrmBase d && d.BattleId == boss.BattleId)
            {
                life += d.Down ? 0 : n.life;
                lifeMax += n.lifeMax;
                shield += d.ShieldHp;
                if (d.Slot < 2)
                    shieldMax += UndyingWyrmBase.MaxWard;
            }
        return true;
    }

    public override bool PreDraw(SpriteBatch spriteBatch, NPC npc, ref BossBarDrawParams drawParams)
    {
        if (npc.ModNPC is not CinderWyrm boss || boss.BattleId == 0)
            return false;
        int width = Math.Min(238, (Main.screenWidth - 28) / 3);
        Point center = drawParams.BarCenter.ToPoint();
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is UndyingWyrmBase d && d.BattleId == boss.BattleId)
                DrawSlot(spriteBatch, d, center.X + width * (d.Slot - 1) - width / 2, center.Y - 27, width - 4);
        return false;
    }

    internal static string Seconds(int ticks) => $"{Math.Max(0, ticks + 5) / 6 * .1f:0.0}s";

    private static void DrawSlot(SpriteBatch batch, UndyingWyrmBase d, int x, int y, int width)
    {
        NPC n = d.NPC;
        float pulse = .5f + .5f * MathF.Sin(Main.GlobalTimeWrappedHourly * (d.OverloadActive ? 18 : 7));
        Color soul = WyrmArt.Soul(d.Slot);
        Color tint = d.Down ? Color.Lerp(soul, Color.White, pulse * (d.OverloadActive ? .92f : .38f)) : soul;
        Color rim = Color.Lerp(new Color(124, 114, 126), tint, .35f);
        void Rect(int dx, int dy, int w, int h, Color color)
        {
            if (w > 0)
                batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x + dx, y + dy, w, h), color);
        }

        Rect(0, 2, width, 50, Color.Black * .85f);
        Rect(2, 0, width - 4, 52, rim);
        Rect(4, 2, width - 8, 48, new Color(23, 18, 32));
        Rect(8, 3, width - 16, 1, tint * .55f);
        int icon = n.GetBossHeadTextureIndex();
        if (icon >= 0)
        {
            var tex = TextureAssets.NpcHeadBoss[icon].Value;
            batch.Draw(tex, new Vector2(x + 23, y + 24), null, Color.White, 0, tex.Size() * .5f,
                32f / Math.Max(tex.Width, tex.Height), 0, 0);
        }

        int length = width - 52;
        float fraction = d.Down ? d.CasketTimer / (float)UndyingWyrmsWorldSystem.CasketDuration : n.life / (float)n.lifeMax;
        int fill = (int)(length * Math.Clamp(fraction, 0, 1));
        Rect(43, 24, length + 2, 19, Color.Black);
        Rect(44, 25, length, 17, new Color(54, 42, 56));
        Rect(44, 25, fill, 17, tint * .72f);
        Rect(44, 25, fill, 3, tint);
        Rect(44, 43, length * d.ShieldHp / UndyingWyrmBase.MaxWard, 4, Color.Lavender);
        string title = n.TypeName;
        float scale = Math.Min(.76f, (length - 22) / Math.Max(1f, FontAssets.MouseText.Value.MeasureString(title).X));
        Utils.DrawBorderString(batch, title, new Vector2(x + 44, y + 14), tint, scale, 0, .5f);
        bool collapse = d.BattleState == WyrmBattleState.FinalCollapse;
        if (!collapse)
        {
            string label = d.Down ? Seconds(d.CasketTimer) : $"{n.life} / {n.lifeMax}";
            float size = Math.Min(d.Down ? .88f : .7f, length / Math.Max(1f, FontAssets.MouseText.Value.MeasureString(label).X));
            Utils.DrawBorderString(batch, label, new Vector2(x + 44 + length * .5f, y + 33), Color.White, size, .5f, .5f);
        }
        if (!d.Down && (d.Armored || d.DownMask != 0 || d.WardBrokenTimer > 0))
        {
            // A closed bone ring denotes damage reduction. Two separated arcs denote vulnerability.
            Color badge = d.Armored ? Color.Lavender : d.OverloadActive ? Color.White : Color.Orange;
            Vector2 at = new(x + width - 16, y + 14);
            for (int i = 0; i < 12; i++)
            {
                if (!d.Armored && i % 6 == 2)
                    continue;
                float a = i * MathHelper.TwoPi / 12;
                batch.Draw(TextureAssets.MagicPixel.Value, at + a.ToRotationVector2() * 6, new Rectangle(0, 0, 1, 1),
                    badge, a, new Vector2(.5f), new Vector2(2, 4), 0, 0);
            }
        }
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class UndyingWyrmsRadarSystem : ModSystem
{
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        if (index >= 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Wyrm Radar", Draw, InterfaceScaleType.None));
    }

    private static bool Draw()
    {
        if (Main.gameMenu || Main.mapFullscreen || Main.hideUI)
            return true;
        Vector2 half = Main.ScreenSize.ToVector2() * .5f;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.ModNPC is not UndyingWyrmBase d || d.BattleId == 0 ||
                d.BattleState is WyrmBattleState.FinalCollapse or WyrmBattleState.IntroRitual)
                continue;
            Vector2 delta = Vector2.Transform(n.Center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) - half;
            if (Math.Abs(delta.X) <= half.X && Math.Abs(delta.Y) <= half.Y)
                continue;
            // Nested margins keep parallel bearings and their countdowns readable.
            Vector2 bounds = half - new Vector2(48, 46) - Vector2.One * (36 * d.Slot);
            bounds = Vector2.Max(bounds, new Vector2(16f, 16f));
            float divisor = Math.Max(Math.Abs(delta.X) / bounds.X, Math.Abs(delta.Y) / bounds.Y);
            Vector2 p = half + delta / Math.Max(1e-4f, divisor);
            float angle = delta.ToRotation();
            Color tint = WyrmArt.Soul(d.Slot);
            for (int side = -1; side <= 1; side += 2)
            {
                float rotation = angle + side * .6f;
                for (int i = 0; i < 2; i++)
                    Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, p, new Rectangle(0, 0, 1, 1),
                        i == 0 ? Color.Black : tint, rotation, new Vector2(1, .5f), new Vector2(17, i == 0 ? 8 : 4), 0, 0);
            }
            Vector2 center = p - angle.ToRotationVector2() * 32;
            if (d.Down)
                Utils.DrawBorderString(Main.spriteBatch, UndyingWyrmsBossBar.Seconds(d.CasketTimer), center,
                    d.OverloadActive ? Color.White : tint, .85f, .5f, .5f);
            else if (d.Aiming || d.Charging)
                Main.spriteBatch.Draw(WyrmArt.Texture("SoulStar"), center, null, tint, angle, new Vector2(32), .45f, 0, 0);
        }
        return true;
    }
}
