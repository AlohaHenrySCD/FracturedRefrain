using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace FracturedRefrain.Common.SeaStation;

internal interface ISeaJourney
{
    bool Inside { get; }
    bool AtHome { get; }
    void Cross();
}

// Keep all optional dependency references on the conditionally loaded class.
[ExtendsFromMod("SubworldLibrary")]
public sealed class SeaStationSubworld : Subworld, ISeaJourney
{
    public override int Width => 2400;
    public override int Height => 800;
    // Native world saves keep tile entities, painted blocks and chest contents
    // together, scoped to the parent world. Generate only runs on first visit.
    public override bool ShouldSave => true;
    public override List<GenPass> Tasks => [new PassLegacy("SeaStation", Generate)];

    public override void Load() => SeaVisit.Journey = this;
    public override void Unload() => SeaVisit.Journey = null;
    bool ISeaJourney.Inside => SubworldSystem.IsActive<SeaStationSubworld>();
    bool ISeaJourney.AtHome => SubworldSystem.Current == null;

    void ISeaJourney.Cross()
    {
        if (SubworldSystem.IsActive<SeaStationSubworld>())
            SubworldSystem.Exit();
        else if (SubworldSystem.Current == null)
            SubworldSystem.Enter<SeaStationSubworld>();
    }

    // Subworld Library has already opened the menu batch here.
    public override void DrawMenu(GameTime gameTime)
    {
        if (!Main.dedServ)
            SeaPassage.DrawCurtain(1f);
    }

    private static void Generate(GenerationProgress progress, GameConfiguration config)
    {
        progress.Message = SeaVisit.Text("Journey");
        Main.worldSurface = 350;
        Main.rockLayer = 475;
        Main.spawnTileX = SeaVisit.Center - 42;
        Main.spawnTileY = SeaVisit.Deck;
        Main.dayTime = true;
        Main.time = 27000;
        SeaLayout.Build();
        progress.Set(1);
    }
}
