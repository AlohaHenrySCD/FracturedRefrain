using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Systems.SkyAi;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace FracturedRefrain.Common.Subworlds;

[ExtendsFromMod("SubworldLibrary")]
public sealed class StarSeaSubworld : Subworld, IHarborTravel
{
    private const string Key = "FracturedRefrain.StarSea";
    public override int Width => HarborMap.WorldWidth;
    public override int Height => 1950;
    public override bool ShouldSave => true;
    public override List<GenPass> Tasks => [new PassLegacy("ThousandSails", (progress, _) =>
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        progress.Message = Language.GetTextValue(HarborSystem.Key + "Loading");
        SetWorldLayers();
        HarborMap.Generate();
        HarborMap.BuildLandfalls();
        SkyAiWorldSystem.EnsureNeon();
        progress.Set(1);
    })];

    private static void SetWorldLayers()
    {
        // Vanilla scans from worldSurface - 10 on arrival and again at night.
        Main.worldSurface = HarborMap.Floor;
        Main.rockLayer = Main.maxTilesY * 3 / 4;
    }

    public override void PostReadFile()
    {
        // Earlier Star Sea files stored both depths beyond the bottom of the tile map.
        if (Main.netMode != NetmodeID.MultiplayerClient &&
            !(Main.worldSurface >= HarborMap.Floor && Main.worldSurface < Main.rockLayer &&
              Main.rockLayer < Main.UnderworldLayer))
            SetWorldLayers();
        HarborSystem.RefreshFinishes();
        SkyAiWorldSystem.EnsureNeon();
        base.PostReadFile();
    }

    public override void Load() => HarborMap.Travel = this;
    public override void Unload() => HarborMap.Travel = null;
    bool IHarborTravel.Active => SubworldSystem.IsActive<StarSeaSubworld>();
    void IHarborTravel.Enter(int player)
    {
        if (Main.netMode == NetmodeID.Server)
            SubworldSystem.MovePlayerToSubworld<StarSeaSubworld>(player);
        else
            SubworldSystem.Enter<StarSeaSubworld>();
    }
    void IHarborTravel.Exit() => SubworldSystem.Exit();

    public override void CopyMainWorldData() => SubworldSystem.CopyWorldData(Key, new TagCompound
    {
        ["SkyAiGoodWorld"] = Main.getGoodWorld,
        ["Mode"] = Main.GameMode, ["Hardmode"] = Main.hardMode, ["MoonLord"] = NPC.downedMoonlord
    });

    public override void ReadCopiedMainWorldData()
    {
        if (!HarborMap.Active)
            return;
        TagCompound data = SubworldSystem.ReadCopiedWorldData<TagCompound>(Key);
        SkyAiWorldSystem.SkyAiGoodWorld = data.GetBool("SkyAiGoodWorld");
        Main.GameMode = data.GetInt("Mode");
        Main.hardMode = data.GetBool("Hardmode");
        NPC.downedMoonlord = data.GetBool("MoonLord");
    }

    public override void ReadCopiedSubworldData()
    {
        if (Main.netMode == NetmodeID.SinglePlayer && SubworldSystem.Current == null)
            ShatteredFirmamentSystem.Returning = true;
    }
}
