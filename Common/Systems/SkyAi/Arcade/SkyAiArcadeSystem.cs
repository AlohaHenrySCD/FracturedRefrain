using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Systems.SkyAi.Neon;
using Microsoft.Xna.Framework;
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

    internal static int Phase(SkyAiSession s) => s.Kind == SkyAiKind.ChatGPT
        ? (s.Stage >= 3 ? s.Stage : 1)
        : (s.SecondPhase || s.Boss.NPC.life * 2 <= s.Boss.NPC.lifeMax ? 2 : 1);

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
            if (count > 0 && count != ready && !NeonHudSystem.IsMaskingActive)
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
            if (!NeonHudSystem.IsMaskingActive && age is 0 or 7 or 14)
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
        if (NeonHudSystem.IsMaskingActive)
            return;
        if (flash < 18)
            Note(0.9f);
        flash = 24;
        sparks.Add((Main.LocalPlayer.Center + side, side.ToRotation(), elapsed));
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.netMode == NetmodeID.Server || !SkyAiArcadeSceneEffect.InRange(Main.LocalPlayer) ||
            Main.mapFullscreen || Main.hideUI || NeonHudSystem.IsMaskingActive)
            return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Ingame Options");
        if (index < 0)
            return;
        if (current != null || result > 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Sky AI Arcade", DrawHud, InterfaceScaleType.UI));
        if (sparks.Count > 0 || current == null && result == 0)
            layers.Insert(index, new LegacyGameInterfaceLayer("FracturedRefrain: Sky AI Core", DrawWorld, InterfaceScaleType.Game));
    }
}
