using System.Collections.Generic;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;

namespace FracturedRefrain.Common.Subworlds;

[ExtendsFromMod("SubworldLibrary")]
public sealed class ShatteredFirmamentSubworld : Subworld, IFirmamentTravel
{
    private const string DataKey = "FracturedRefrain.Firmament";
    public override int Width => 3200;
    public override int Height => 1400;
    public override bool ShouldSave => true;
    public override List<GenPass> Tasks => [new PassLegacy("ShatteredFirmament", Generate)];

    public override void Load() => ShatteredFirmamentSystem.Travel = this;
    public override void Unload() => ShatteredFirmamentSystem.Travel = null;
    bool IFirmamentTravel.InMainWorld => SubworldSystem.Current == null;
    bool IFirmamentTravel.InFirmament => SubworldSystem.IsActive<ShatteredFirmamentSubworld>();

    void IFirmamentTravel.Enter(int player)
    {
        if (Main.netMode == NetmodeID.Server)
            SubworldSystem.MovePlayerToSubworld<ShatteredFirmamentSubworld>(player);
        else
            SubworldSystem.Enter<ShatteredFirmamentSubworld>();
    }

    void IFirmamentTravel.Exit() => SubworldSystem.Exit();

    private static void Generate(GenerationProgress progress, GameConfiguration configuration)
    {
        progress.Message = Language.GetTextValue(ShatteredFirmamentSystem.TextKey + "Loading");
        ShatteredFirmamentSystem.BuildTerrain(existingWorld: false);
        SkyAiWorldSystem.EnsureSites();
        progress.Set(1);
    }

    public override void PostReadFile()
    {
        // WorldIO has restored the existing map, including player builds and mod entities.
        try
        {
            ShatteredFirmamentSystem.BuildTerrain(existingWorld: true);
            SkyAiWorldSystem.EnsureSites();
        }
        catch (System.Exception ex)
        {
            Mod.Logger.Warn("Could not finish optional firmament structures on load.", ex);
        }
        base.PostReadFile();
    }

    public override void CopyMainWorldData()
    {
        SubworldSystem.CopyWorldData(DataKey, new TagCompound
        {
            ["MoonLord"] = NPC.downedMoonlord,
            ["SkyAiGoodWorld"] = Main.getGoodWorld,
            ["Mode"] = Main.GameMode,
            ["Hardmode"] = Main.hardMode,
            ["Shattered"] = ShatteredFirmamentSystem.FirmamentShattered
        });
    }

    public override void ReadCopiedMainWorldData()
    {
        if (!SubworldSystem.IsActive<ShatteredFirmamentSubworld>())
            return;
        TagCompound data = SubworldSystem.ReadCopiedWorldData<TagCompound>(DataKey);
        NPC.downedMoonlord = data.GetBool("MoonLord");
        SkyAiWorldSystem.SkyAiGoodWorld = data.GetBool("SkyAiGoodWorld");
        Main.GameMode = data.GetInt("Mode");
        Main.hardMode = data.GetBool("Hardmode");
        ShatteredFirmamentSystem.FirmamentShattered = data.GetBool("Shattered");
    }

    // Called after the main world has been reloaded and ClearWorld has run.
    public override void ReadCopiedSubworldData()
    {
        if (Main.netMode == NetmodeID.SinglePlayer && SubworldSystem.Current == null)
            ShatteredFirmamentSystem.Returning = true;
    }

    public override bool ChangeAudio()
    {
        if (!Main.gameMenu || Main.netMode == NetmodeID.Server)
            return false;
        Main.newMusic = MusicID.OtherworldlySpace;
        return true;
    }

    public override void DrawMenu(GameTime gameTime)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        ShatteredFirmamentSky.DrawVault(Main.spriteBatch, (float)gameTime.TotalGameTime.TotalSeconds, 1f, true);
        base.DrawMenu(gameTime);
    }
}
