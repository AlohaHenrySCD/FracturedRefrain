using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Buffs.ShamanGrove;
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
        RegisterFurniture();
        var stranger = new HarborStranger();
        typeof(ModType<NPC, ModNPC>).GetProperty("Entity").SetValue(stranger,
            new NPC { type = NPCID.SkeletonMerchant });
        ContentInstance.Register(stranger);
        RegisterItem(new MiasmaPotion(), ItemID.ObsidianSkinPotion);
        RegisterBuff(new GroveErosion(), BuffID.Poisoned);
        RegisterBuff(new MiasmaWard(), BuffID.ObsidianSkin);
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

    // Use actual mod tile IDs so WorldGen runs TileLoader.CheckModTile on each segment.
    internal static readonly Dictionary<ushort, ModItem> Furniture = new();

    private static void RegisterFurniture()
    {
        const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic;
        var registry = (IList<ModTile>)typeof(TileLoader).GetField("tiles", hidden).GetValue(null);
        var assembly = typeof(HarborFurniture).Assembly;
        // tML reserves the first slot for unloaded content. CheckModTile skips it.
        registry.Add(null);
        typeof(TileLoader).GetMethod("ReserveTileID", hidden).Invoke(null, null);
        foreach (var type in assembly.GetTypes().Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(HarborFurniture))))
        {
            var tile = (ModTile)Activator.CreateInstance(type);
            var id = (int)typeof(TileLoader).GetMethod("ReserveTileID", hidden).Invoke(null, null);
            typeof(ModBlockType).GetProperty("Type").SetValue(tile, (ushort)id);
            registry.Add(tile);
            ContentInstance.Register(tile);
        }
        Main.PylonSystem = new();
        SetFactory.ResizeArrays(false);
        typeof(TileLoader).GetMethod("ResizeArrays", hidden).Invoke(null, [false]);
        foreach (var tile in registry.OfType<HarborFurniture>())
        {
            tile.SetStaticDefaults();
            var item = (ModItem)Activator.CreateInstance(assembly.GetType(
                "FracturedRefrain.Content.Items.Harbor." + tile.Name[..^4], true));
            RegisterItem(item, ItemID.CopperCoin + Furniture.Count);
            item.SetDefaults();
            Furniture.Add(tile.Type, item);
        }
        // Populate the loader's automatic placeable-item drop map without a content pack.
        var samples = ContentSamples.ItemsByType;
        ContentSamples.ItemsByType = new();
        var empty = new Item();
        for (int i = 0; i < ItemLoader.ItemCount; i++)
            ContentSamples.ItemsByType[i] = empty;
        foreach (var item in Furniture.Values)
            ContentSamples.ItemsByType[item.Type] = item.Item;
        typeof(TileLoader).GetMethod("FinishSetup", hidden).Invoke(null, null);
        ContentSamples.ItemsByType = samples;
    }

    private static void RegisterBuff(ModBuff buff, int type)
    {
        typeof(ModBuff).GetProperty("Type").SetValue(buff, type);
        ContentInstance.Register(buff);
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
