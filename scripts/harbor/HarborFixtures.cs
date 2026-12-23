using System;
using System.Collections.Generic;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.ShamanGrove;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.Walls.Harbor;
using FracturedRefrain.Content.Walls.SkyAi.Arcade;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Systems.SkyAi.SkyAiLayout;

internal static class HarborFixtures
{
    internal static readonly Dictionary<ushort, HarborWall> Finishes = new();

    internal static void Register()
    {
        var stranger = new HarborStranger();
        typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(stranger,
            new NPC { type = NPCID.SkeletonMerchant });
        ContentInstance.Register(stranger);
        RegisterItem(new EmeraldLeaf(), ItemID.Emerald);
        RegisterItem(new RubyFlame(), ItemID.Ruby);
        RegisterWall(new ArcadeScreenWall(), WallID.RubyGemspark);
        RegisterWall(new ArcadeCasingWall(), WallID.RubyGemsparkOff);
        RegisterWall(new AstrolabeGiltWall(), WallID.YellowStucco);
        RegisterWall(new MarinerBrassWall(), WallID.CopperBrick);
        RegisterWall(new TideShingleWall(), WallID.BluegreenWallpaper);
        RegisterWall(new MadderSailWall(), WallID.RedStucco);
        RegisterWall(new LanternAmberWall(), WallID.OrangeStainedGlass);
        RegisterWall(new DawnGlassWall(), WallID.YellowStainedGlass);
        RegisterWall(new StarlightOpalWall(), WallID.PlatinumBrick);

        // Distinct vanilla IDs preserve the cabinet's collision rules without
        // changing the SDK's shared tile tables or loading textures.
        var types = (ushort[,])typeof(SkyAiStructureTile)
            .GetField("Types", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        foreach (Part part in Enum.GetValues<Part>())
            types[(int)SkyAiKind.Claude, (int)part] = part switch
            {
                Part.Brick => TileID.AmethystGemspark,
                Part.Lamp => TileID.LivingFire,
                Part.Core => TileID.LivingDemonFire,
                Part.Platform => TileID.TeamBlockRedPlatform,
                Part.Bezel => TileID.TopazGemspark,
                Part.Marquee => TileID.SapphireGemspark,
                Part.Speaker => TileID.EmeraldGemspark,
                Part.Deck => TileID.RubyGemspark,
                Part.Trim => TileID.DiamondGemspark,
                Part.Button => TileID.LivingCursedFire,
                _ => throw new ArgumentOutOfRangeException(nameof(part))
            };
    }

    private static void RegisterItem(ModItem item, int type)
    {
        typeof(ModType<Item, ModItem>).GetProperty("Entity").SetValue(item, new Item(type));
        ContentInstance.Register(item);
    }

    private static void RegisterWall(ModWall wall, ushort type)
    {
        typeof(ModBlockType).GetProperty(nameof(ModBlockType.Type)).SetValue(wall, type);
        ContentInstance.Register(wall);
        if (wall is HarborWall finish)
            Finishes.Add(type, finish);
    }
}
