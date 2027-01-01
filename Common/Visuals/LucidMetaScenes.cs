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
    private static Asset<Texture2D> _fer, _portrait, _barnaby;
    private static bool _portraitShot;
    private static int _personalExposure;
    private static string _lastDragLine;
    private static uint _lastDragTick;

    internal static void Load()
    {
        _fer = ModContent.Request<Texture2D>("FracturedRefrain/Content/NPCs/Fer_Shimmer");
        _portrait = ModContent.Request<Texture2D>("FracturedRefrain/Assets/UI/FerPortrait_Shimmer");
        _barnaby = ModContent.Request<Texture2D>("FracturedRefrain/Content/NPCs/Fer_Barnaby");
    }

    internal static void Unload() => _fer = _portrait = _barnaby = null;

    private static void ResetDialogue()
    {
        _personalExposure = 0;
        _portraitShot = false;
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

    // Nearby shutters refresh the shared film effect, but only our own shot can
    // start a portrait and its dialogue. Never replay cues from a draw callback.
    internal static void UpdateDialogue(Player player)
    {
        if (Main.gameMenu || player is not { active: true, dead: false } ||
            player.GetModPlayer<LucidSnapshotPlayer>() is not { Equipped: true } mp)
        {
            ResetDialogue();
            return;
        }

        LucidBattleDialogue.Update();
        if (_personalExposure > 0)
        {
            _personalExposure--;
            if (_personalExposure == LucidSnapshotPlayer.RealityVisualDuration - LucidRealityVisualSystem.ShutterTotalTicks)
            {
                if (_portraitShot)
                    Say(Keys + "Fer", 3);
                else
                    SayRandom("RealityShutter", 2);
            }
            else if (_personalExposure == 90)
                Say(Keys + "Develop", 2);
        }
        if (mp.PageTimer == 89)
            Say(Keys + "Turn", 2, yell: true);
        if (mp.RetakeTimer == 72)
            Say(Keys + "Retake", 3, yell: true);
    }

    internal static void Expose()
    {
        Player player = Main.LocalPlayer;
        _personalExposure = LucidSnapshotPlayer.RealityVisualDuration;
        _portraitShot = false;
        LucidSnapshotPlayer mp = player.GetModPlayer<LucidSnapshotPlayer>();
        if (mp.CompanionInitialized && Vector2.DistanceSquared(mp.CompanionPos, Main.MouseWorld) <= 54 * 54)
            _portraitShot = true;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is Fer && npc.Hitbox.Distance(Main.MouseWorld) < 24)
                _portraitShot = true;
    }

    internal static bool DrawShimmer(SpriteBatch sb, Vector2 at, int facing, float tilt)
    {
        if (!ModVfxAssets.TryGet(_fer, out var sprite))
            return false;
        Rectangle src = sprite.Frame(1, 25);
        sb.Draw(sprite, at, src, Color.White, tilt, src.Size() * .5f, 1.22f,
            facing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        return true;
    }

    // A tiny print on the enemy's real hitbox keeps custom boss telegraphs visible.
    internal static void DrawNegative(SpriteBatch sb, NPC npc, float alpha)
    {
        if (!LucidRealityVisualSystem.RealityClosed || npc.realLife >= 0 && npc.realLife != npc.whoAmI)
            return;
        Vector2 p = npc.Top - Main.screenPosition - new Vector2(0, 19);
        if (p.X < -60 || p.Y < -60 || p.X > Main.screenWidth + 60 || p.Y > Main.screenHeight + 60)
            return;
        int id = npc.type switch
        {
            NPCID.EyeofCthulhu or NPCID.Retinazer or NPCID.Spazmatism => ItemID.Lens,
            NPCID.SkeletronHead or NPCID.SkeletronPrime or NPCID.SkeletronHand => ItemID.Bone,
            NPCID.KingSlime or NPCID.QueenSlimeBoss => ItemID.Gel,
            NPCID.QueenBee => ItemID.BottledHoney,
            NPCID.WallofFlesh => ItemID.GuideVoodooDoll,
            NPCID.Plantera => ItemID.JungleRose,
            NPCID.DukeFishron => ItemID.TruffleWorm,
            NPCID.MoonLordCore => ItemID.FallenStar,
            _ => npc.wet ? ItemID.WaterBucket : npc.noGravity ? ItemID.Feather :
                npc.defense > 30 ? ItemID.Chain : ItemID.Book
        };
        if (TextureAssets.Item[id] is not { IsLoaded: true })
            Main.instance.LoadItem(id);
        if (!ModVfxAssets.TryGet(TextureAssets.Item[id], out var icon))
            return;
        float angle = .085f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3 + npc.whoAmI);
        PaperPiece(sb, p, 32, 38, Paper * alpha, angle);
        p.Y -= 3;
        PaperPiece(sb, p, 28, 28, Ink * alpha, angle);
        Rectangle src = Main.itemAnimations[id]?.GetFrame(icon) ?? icon.Bounds;
        sb.Draw(icon, p, src, Paper * alpha, angle, src.Size() * .5f, 24f / Math.Max(src.Width, src.Height), 0, 0);
    }

    private static void DrawPage(SpriteBatch sb, LucidSnapshotPlayer mp)
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (mp.ShutterHoldTicks > 0)
        {
            float f = Math.Clamp(mp.ShutterHoldTicks / 45f, 0, 1);
            Vector2 at = new(size.X * .5f, size.Y * .78f);
            Film(sb, at, f, .94f, .67f);
            Caption(sb, at - Vector2.UnitY * 27, Language.GetTextValue(Keys + (f < .22f ? "Photo" : "Charge")), Paper);
            Glint(sb, size - new Vector2(18, 14), 260 * f, f);
            return;
        }

        float age = 90 - mp.PageTimer;
        float fade = Math.Clamp(mp.PageTimer / 24f, 0, 1);
        float sweep = MathHelper.SmoothStep(1.04f, -.24f, age / 66);
        // Keep the loose scraps on the exact fold used by LucidPageTurnSystem.
        for (int i = 0; i < 30; i++)
        {
            float y = (i * .618f) % 1;
            float x = (sweep - .35f * y) / .65f;
            if (x is < -.1f or > 1.1f)
                continue;
            float flutter = age * .15f + i * 13;
            Vector2 p = new Vector2(x, y) * size + new Vector2(MathF.Sin(flutter) * 37, MathF.Cos(flutter) * 22);
            float w = 6 + i % 4 * 4;
            PaperPiece(sb, p, w, 2 + MathF.Abs(MathF.Cos(flutter)) * 6, (i % 3 == 0 ? Silver : Paper) * (.8f * fade), flutter);
            if (i % 4 == 0)
                Glint(sb, p, 33, fade, true);
        }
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
