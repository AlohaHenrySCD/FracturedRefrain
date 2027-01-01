using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.NPCs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Visuals;

internal static partial class LucidMetaVisuals
{
    private static Asset<Texture2D> _barnaby;
    private static string _lastDragLine;
    private static uint _lastDragTick;

    internal static void Load()
    {
        _barnaby = ModContent.Request<Texture2D>("FracturedRefrain/Content/NPCs/Fer_Barnaby");
    }

    internal static void Unload() => _barnaby = null;

    private static void ResetDialogue()
    {
        _lastDragLine = null;
        LucidBattleDialogue.Reset();
    }

    internal static void SayDrag(string group)
    {
        if (_lastDragLine == group && Main.GameUpdateCount - _lastDragTick < 210)
            return;
        _lastDragLine = group;
        _lastDragTick = Main.GameUpdateCount;
        SayRandom(group, group is "DragBar" or "DragFerEgg" ? 2 : 1);
    }

    internal static void SayRandom(string group, int priority)
    {
        int index = Random.Shared.Next(3);
        bool barnaby = index == 1 && (group is "DragTownNPC" or "EraseProj");
        Say($"Mods.FracturedRefrain.Common.LucidSnapshot.Lines.{group}_{index}", priority,
            barnaby || group is "DragBoss" or "DragFerEgg" or "DragBar", barnaby);
    }

    private static void Say(string key, int priority, bool yell = false, bool barnaby = false)
    {
        string text = Language.GetTextValue(key);
        if (text != key)
            LucidBattleDialogue.Say(text, priority, yell, barnaby);
    }

    internal static void UpdateDialogue(Player player)
    {
        if (Main.gameMenu || player is not { active: true, dead: false } ||
            player.GetModPlayer<LucidSnapshotPlayer>() is not { Equipped: true } mp)
        {
            ResetDialogue();
            return;
        }

        LucidBattleDialogue.Update();
        if (mp.RetakeTimer == 72)
            Say(Keys + "Retake", 3, yell: true);
    }

    private static void DrawRetake(SpriteBatch sb, int remaining)
    {
        float age = 90 - remaining;
        float tear = MathHelper.SmoothStep(0, 1, (age - 18) / 20);
        float crush = MathHelper.SmoothStep(0, 1, (age - 38) / 20);
        float toss = Math.Clamp((age - 58) / 32f, 0, 1);
        float alpha = Math.Clamp(Math.Min(age + 1, remaining) / 7f, 0, 1);
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 center = size * new Vector2(.5f, .32f);
        float half = Math.Min(188, size.X * .255f);
        Vector2 hand = center + new Vector2(half + 28, 0);
        Vector2 ball = hand + new Vector2(toss * size.X * .34f, -MathF.Sin(toss * MathHelper.Pi) * 94 + 146 * toss * toss);
        Vector2 fer = hand + new Vector2(34 + 140 * (1 - MathHelper.SmoothStep(0, 1, age / 26)), MathF.Sin(age * .15f) * 7);
        Glint(sb, fer, 154, alpha * .72f);

        if (age < 58)
        {
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            string death = Language.GetTextValue(Keys + "Slain");
            float scale = Math.Min(.92f, (half * 2 - 26) / Math.Max(1, font.MeasureString(death).X));
            int mid = death.Length / 2;
            for (int i = 0; i < 2; i++)
            {
                int sign = i * 2 - 1;
                float angle = sign * tear * .14f + crush * sign * 1.1f;
                float shrink = 1 - crush * .94f;
                Vector2 p = Vector2.Lerp(center + new Vector2(sign * (half * .5f + tear * 31), sign * tear * 11), hand, crush);
                Vector2 normal = angle.ToRotationVector2();
                Vector2 down = new(-normal.Y, normal.X);
                PaperPiece(sb, p, half * shrink, 92 * shrink, Paper * alpha, angle);
                PaperPiece(sb, p - down * (4 * shrink), (half - 8) * shrink, 72 * shrink, Ink * alpha, angle);
                if (tear > 0)
                    for (int j = 0; j < 12; j++)
                    {
                        Vector2 edge = p + (down * (j * 7 - 38) - normal * (sign * half * .5f)) * shrink;
                        PaperPiece(sb, edge, (5 + j * 7 % 9) * shrink, 8 * shrink, Paper * alpha, angle + .3f * sign);
                    }
                if (age >= 18)
                {
                    string text = sign < 0 ? death[..mid] : death[mid..];
                    Vector2 origin = font.MeasureString(text) * .5f;
                    sb.DrawString(font, text, p - down * 4, new Color(255, 106, 121) * (alpha * (1 - crush)),
                        angle, origin, scale * shrink, SpriteEffects.None, 0);
                }
            }
            if (age < 18)
            {
                PaperPiece(sb, center - Vector2.UnitY * 4, 12, 72, Ink * alpha);
                sb.DrawString(font, death, center - Vector2.UnitY * 4, new Color(255, 106, 121) * alpha,
                    0, font.MeasureString(death) * .5f, scale, SpriteEffects.None, 0);
            }
        }

        if (ModVfxAssets.TryGet(ModVfxAssets.FerCompanionStarry, out var sprite))
        {
            Rectangle frame = sprite.Frame(1, 8, 0, 4 + (int)(age / 6) % 4);
            sb.Draw(sprite, fer, frame, Color.White * alpha, -.2f * tear + .34f * crush, frame.Size() * .5f,
                1.05f, SpriteEffects.FlipHorizontally, 0);
        }
        if (age >= 49)
        {
            Glint(sb, ball, 65, alpha);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.4f + toss * 8;
                Vector2 pos = ball + a.ToRotationVector2() * (6 + (1 - crush) * 35);
                PaperPiece(sb, pos, 12, 9, (i % 3 == 0 ? Silver : Paper) * alpha, a);
            }
            if (ModVfxAssets.TryGet(_barnaby, out var bear))
            {
                Vector2 chase = Vector2.Lerp(fer + new Vector2(-28, 37), ball, .78f);
                sb.Draw(bear, chase, null, Color.White * alpha, toss, bear.Size() * .5f, 1.2f, SpriteEffects.FlipHorizontally, 0);
            }
        }
    }
}
