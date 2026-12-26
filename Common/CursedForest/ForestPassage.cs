using System.Collections.Generic;
using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Common.Systems;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace FracturedRefrain.Common.CursedForest;

// Keep all references to the optional library on the conditionally loaded type.
internal interface IForestPassage
{
    bool Inside { get; }
    void Cross();
}

[ExtendsFromMod("SubworldLibrary")]
public sealed class CursedForestSubworld : Subworld, IForestPassage
{
    private const string ParentKey = "FracturedRefrain.ForestParent";
    public override int Width => ForestMap.Width;
    public override int Height => ForestMap.Height;
    public override bool ShouldSave => true;
    public override List<GenPass> Tasks => [new PassLegacy("CursedForest", Build)];

    public override void Load() => ForestWorld.Passage = this;
    public override void Unload() => ForestWorld.Passage = null;
    bool IForestPassage.Inside => SubworldSystem.IsActive<CursedForestSubworld>();

    void IForestPassage.Cross()
    {
        if (SubworldSystem.IsActive<CursedForestSubworld>())
            SubworldSystem.Exit();
        else
            SubworldSystem.Enter<CursedForestSubworld>();
    }

    public override void CopyMainWorldData()
    {
        // On a direct hop from the port SWL calls this a second time while
        // ActiveWorldFileData still points at the port. Keep the original key.
        string home = ForestWorld.ParentId;
        SubworldSystem.CopyWorldData(ParentKey, string.IsNullOrEmpty(home)
            ? Main.ActiveWorldFileData.UniqueId.ToString("N") : home);
    }

    public override void ReadCopiedMainWorldData() =>
        ForestWorld.ParentId = SubworldSystem.ReadCopiedWorldData<string>(ParentKey);

    private static void Build(GenerationProgress progress, GameConfiguration config)
    {
        progress.Message = Language.GetTextValue(ForestWorld.Key + "Loading");
        Main.worldSurface = 490;
        Main.rockLayer = 620;
        Main.spawnTileX = ForestMap.Shore;
        Main.spawnTileY = ForestMap.Floor;
        Main.dayTime = true;
        Main.time = 27000;
        ForestLandscape.Generate();
        progress.Set(1);
    }

    public override void PostReadFile()
    {
        // A second visitor joins the running server. Only loading a new session resets the forest.
        if (!ForestWorld.Resolved)
            ForestLandscape.Generate();
        else
            ForestLandscape.ApplyState();
        base.PostReadFile();
    }
}

public sealed class ForestCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "forest";
    public override string Usage => "/forest [hint]";
    public override string Description => Language.GetTextValue(ForestWorld.Key + "Command");

    internal static string PassageError => ForestWorld.Passage == null ? "Missing" :
        ForestWorld.Fighting ? "Locked" :
        ShatteredFirmamentSystem.InMainWorld || FirmamentPort.Active || ForestWorld.Active ? null : "Unavailable";

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args is ["hint"])
        {
            if (ForestStory.Exploring)
                JourneyCard.Unfold();
            string hint = ForestWorld.Active ? ForestJourney.Hint(caller.Player) :
                ForestWorld.Passage == null ? Language.GetTextValue(ForestWorld.Key + "Missing") : Description;
            caller.Reply(hint, new Microsoft.Xna.Framework.Color(157, 240, 225));
            return;
        }
        if (args.Length != 0 || caller.Player.dead || caller.Player.ghost)
        {
            caller.Reply(Usage);
            return;
        }
        if (PassageError is { } why)
            caller.Reply(Language.GetTextValue(ForestWorld.Key + why));
        else
            ForestWorld.Passage.Cross();
    }
}
