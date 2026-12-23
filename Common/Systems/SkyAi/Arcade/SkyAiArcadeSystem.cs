using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Systems.SkyAi.Arcade;

[Autoload(Side = ModSide.Client)]
public sealed partial class SkyAiArcadeSystem : ModSystem
{
    private const string Prefix = "Mods.FracturedRefrain.Common.SkyAi.Arcade.";
    private const int CueFrames = 50, ResultFrames = 160;
    private readonly ArcadeGraze tracker = new();
    private SkyAiSession current;
    private SkyAiKind kind;
    private int ready, elapsed, phase, cue, result, grazes, best, flash;
    private bool cleared;
    private string bossName;

    private static string Text(string key, params object[] args) => Language.GetTextValue(Prefix + key, args);
    private int Score => grazes * 250 + (cleared ? 10000 + Math.Max(0, 18000 - elapsed) : 0);
    private string Time => $"{elapsed / 3600:00}:{elapsed / 60 % 60:00}.{elapsed % 60 * 100 / 60:00}";
    // Death ends participation immediately, so only a surviving player can earn a clear rank.
    private string Rank => (elapsed, grazes) switch
    {
        (<= 5400, >= 20) => "S",
        (<= 9000, >= 10) => "A",
        (<= 14400, _) or (_, >= 5) => "B",
        _ => "C"
    };

    internal static int Phase(SkyAiSession s) =>
        s.SecondPhase || s.Boss.NPC.life <= s.Boss.NPC.lifeMax / 2 ? 2 : 1;

    internal void Prepare(SkyAiSession session)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        ResetRound();
        current = session;
        kind = session.Kind;
        bossName = session.Boss.NPC.TypeName;
    }

    internal void Finish(SkyAiSession session, bool victory)
    {
        if (Main.netMode == NetmodeID.Server || current != session)
            return;
        current = null;
        tracker.Reset();
        sparks.Clear();
        ready = flash = cue = 0;
        if (Main.gameMenu || !SkyAiWorldSystem.InSky)
            return;
        cleared = victory;
        best = Math.Max(best, Score);
        result = ResultFrames;
        if (victory)
            Main.NewText(Text("Report", bossName, Time, Score.ToString("000,000"), grazes, Rank), Color.Gold);
    }

    private void ResetRound()
    {
        current = null;
        cleared = false;
        ready = elapsed = phase = cue = result = grazes = flash = 0;
        tracker.Reset();
        sparks.Clear();
    }

    public override void OnWorldUnload() => ClearWorld();
    public override void ClearWorld()
    {
        ResetRound();
        ModContent.GetInstance<SkyAiArcadeSceneEffect>()?.ResetSky();
    }
    public override void Unload() => ResetRound();

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !SkyAiWorldSystem.InSky)
            return;
        if (result > 0)
        {
            int age = ResultFrames - result--;
            if (age <= 27 && age % 9 == 0)
                Note(cleared ? -0.1f + age / 30f : 0.22f - age / 26f);
            return;
        }
        if (current is not { Valid: true } s || !SkyAiEncounterSystem.Alive(Main.LocalPlayer))
            return;
        if (!s.Fighting)
        {
            int count = (s.RecruitTicks + 39) / 40;
            if (count > 0 && count != ready)
                Note(0.42f - count * 0.22f);
            ready = count;
            return;
        }
        if (SkyAiEncounterSystem.LocalSession != s)
            return;
        elapsed++;
        ready = 0;
        int next = Phase(s);
        if (next > phase)
        {
            phase = next;
            cue = CueFrames;
        }
        if (cue > 0)
        {
            int age = CueFrames - cue--;
            if (age is 0 or 7 or 14)
                Note(0.20f + age * 0.04f);
        }
        if (flash > 0)
            flash--;
        for (int i = sparks.Count - 1; i >= 0; i--)
            if (elapsed - sparks[i].Start >= 12)
                sparks.RemoveAt(i);
        if (s.Inside(Main.LocalPlayer.Center))
            tracker.Update(s, Main.LocalPlayer, this);
        else
            tracker.CancelPending();
    }

    private static void Note(float pitch) =>
        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = pitch, Volume = 0.48f, PitchVariance = 0 });

    internal void Graze(Vector2 side)
    {
        grazes++;
        best = Math.Max(Score, best);
        if (flash < 18)
            Note(0.9f);
        flash = 24;
        sparks.Add((Main.LocalPlayer.Center + side, side.ToRotation(), elapsed));
    }

    public override void PostDrawTiles()
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu)
            return;
        if (HarborMap.Active && HarborSystem.HasArcade && Main.LocalPlayer.GetModPlayer<HarborPlayer>().InArcade)
            Marquee(SkyAiKind.Claude, HarborArcade.Center);
        else if (SkyAiWorldSystem.InSky && SkyAiWorldSystem.ChallengesOpen)
            foreach (SkyAiKind k in SkyAiLayout.Kinds)
                if (SkyAiWorldSystem.TryGetCenter(k, out Point c))
                    Marquee(k, c);

        static void Marquee(SkyAiKind k, Point c)
        {
            // The four marquee rows run from -46 through -43, centered on a tile boundary.
            Vector2 center = SkyAiLayout.World(c, 0, -45) + new Vector2(0, 8) - Main.screenPosition;
            if (center.X < -560 || center.X > Main.screenWidth + 560 || center.Y < -32 || center.Y > Main.screenHeight + 32)
                return;
            Tile tile = Main.tile[c.X, c.Y - 45];
            if (!tile.HasTile || tile.TileType != SkyAiStructureTile.TypeFor(k, SkyAiLayout.Part.Marquee))
                return;
            string title = k switch
            {
                SkyAiKind.Neon => "<<< GEMINI >>>",
                SkyAiKind.DeepSeek => "<<< DEEPSEEK >>>",
                SkyAiKind.Claude => "<<< CLAUDE >>>",
                _ => "<<< CHATGPT >>>"
            };
            Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
            DrawMarquee(title, k, (int)center.X, (int)center.Y);
            Main.spriteBatch.End();
        }
    }

    private static void DrawMarquee(string title, SkyAiKind k, int cx, int cy)
    {
        const int pitch = 48;
        int width = title.Length * pitch - 8, left = cx - width / 2;
        Rect(left - 24, cy - 29, width + 48, 58, Ink * 0.94f);
        float pulse = 0.15f + MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 0.035f;
        // Draw every halo before the sharp 5x7 face so adjacent pixels stay crisp.
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < title.Length; i++)
        {
            ReadOnlySpan<byte> rows = Glyph(title[i]);
            Color neon = ArcadeTile.Neon(k, i / (float)(title.Length - 1));
            Color face = Color.Lerp(neon, Color.White, title[i] is '<' or '>' ? 0.10f : 0.48f);
            for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < 5; x++)
            {
                if ((rows[y] & (16 >> x)) == 0)
                    continue;
                int px = left + i * pitch + x * 8, py = cy - 21 + y * 6;
                if (pass == 0)
                    Rect(px - 5, py - 5, 18, 16, neon * pulse);
                else
                    Rect(px, py, 8, 6, face);
            }
        }
    }

    private static ReadOnlySpan<byte> Glyph(char c) => c switch
    {
        '<' => [2, 4, 8, 16, 8, 4, 2],
        '>' => [8, 4, 2, 1, 2, 4, 8],
        'A' => [14, 17, 17, 31, 17, 17, 17],
        'C' => [14, 17, 16, 16, 16, 17, 14],
        'D' => [30, 17, 17, 17, 17, 17, 30],
        'E' => [31, 16, 16, 30, 16, 16, 31],
        'G' => [14, 17, 16, 23, 17, 17, 14],
        'H' => [17, 17, 17, 31, 17, 17, 17],
        'I' => [14, 4, 4, 4, 4, 4, 14],
        'K' => [17, 18, 20, 24, 20, 18, 17],
        'L' => [16, 16, 16, 16, 16, 16, 31],
        'M' => [17, 27, 21, 21, 17, 17, 17],
        'N' => [17, 25, 25, 21, 19, 19, 17],
        'P' => [30, 17, 17, 30, 16, 16, 16],
        'S' => [15, 16, 16, 14, 1, 1, 30],
        'T' => [31, 4, 4, 4, 4, 4, 4],
        'U' => [17, 17, 17, 17, 17, 17, 14],
        _ => []
    };

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || !SkyAiArcadeSceneEffect.InRange(Main.LocalPlayer) ||
            Main.mapFullscreen || Main.hideUI)
            return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Ingame Options");
        if (index < 0)
            return;
        if (current != null || result > 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Sky AI Arcade", DrawHud, InterfaceScaleType.UI));
        if (sparks.Count > 0 || SkyAiWorldSystem.ChallengesOpen && current == null && result == 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Sky AI Core", DrawWorld, InterfaceScaleType.Game));
    }
}
