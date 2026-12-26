using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

internal static partial class ForestLandscape
{
    private static void BuildGarden()
    {
        for (int i = 0; i < ForestGarden.Flowers.Length; i++)
        {
            int x = ForestGarden.Flowers[i];
            Prop<MothBloom>(x, Surface(x), i);
        }
    }

    internal static Vector2 FlowerFeet(int x) => Feet(x, Surface(x));
}

public sealed class GardenVisit : ModSystem
{
    public override void PostUpdateNPCs()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && ForestStory.Exploring &&
            Main.GameUpdateCount % 15 == 0 && ForestJourney.Reached(ForestBeat.Stag) && !ForestGarden.Done &&
            !NPC.AnyNPCs(ModContent.NPCType<ForestGarden>()))
            ForestStory.Place<ForestGarden>(ForestGarden.At(0));
    }
}

// The child owns the game. Only the server keeps the footprints it saw on turning.
public sealed partial class ForestGarden : ModNPC
{
    internal const string Art = "FracturedRefrain/Common/CursedForest/Garden/";
    internal static readonly int[] Flowers = [750, 740, 727, 713];
    internal static Vector2 At(int i) => ForestLandscape.FlowerFeet(Flowers[i]);
    internal static string Text(string key) => Language.GetTextValue("Mods.FracturedRefrain.ForestGarden." + key);
    internal static bool Done => ForestJourney.Reached(ForestBeat.Garden);

    private static int slot = -1;
    private static ForestGarden Child => (uint)slot < Main.maxNPCs &&
        Main.npc[slot] is { active: true, ModNPC: ForestGarden child } ? child : null;
    private enum Turn { Wait, Run, Watch, Caught, Late, Bloom, Farewell }
    private int Goal => (int)NPC.ai[0];
    private Turn Phase => (Turn)(int)NPC.ai[1];
    private int Age => (int)NPC.ai[2];
    private Turn Cue => Phase == Turn.Caught && Age >= 54 ? Turn.Late : Phase;
    private bool Retry => NPC.ai[3] != 0;
    private int Beat => Retry ? 27 : Goal switch { 1 => 58, 2 => 48, _ => 40 };
    private int Count => Math.Min(3, Age / Beat + 1);
    private readonly List<(Player Runner, Vector2 Feet)> footprints = new();
    internal static bool Playing => ForestStory.Exploring && Child is { Phase: not Turn.Wait };

    public override string Texture => Art + Name;
    public override string LocalizationCategory => "ForestGarden.NPCs";
    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 9;
        NPCID.Sets.NoMultiplayerSmoothingByType[Type] = true;
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
    }

    public override void SetDefaults()
    {
        NPC.aiStyle = -1;
        NPC.width = 36;
        NPC.height = 46;
        NPC.lifeMax = 100;
        NPC.npcSlots = NPC.knockBackResist = 0;
        NPC.friendly = NPC.noGravity = NPC.noTileCollide = NPC.dontTakeDamage = NPC.netAlways = true;
    }

    public override bool CheckActive() => false;
    public override bool CanChat() => ForestStory.Exploring && Phase == Turn.Wait;
    public override string GetChat()
    {
        Main.LocalPlayer.SetTalkNPC(-1);
        ForestJourney.Interact(100);
        return "";
    }

    internal static void Act(Player player, byte action)
    {
        int index = action - 100;
        if ((uint)index >= Flowers.Length || !ForestJourney.Reached(ForestBeat.Stag) ||
            !player.WithinRange(At(index) - Vector2.UnitY * 24, 145))
            return;
        Point p = At(index).ToTileCoordinates();
        Tile tile = Main.tile[p.X, p.Y - 1];
        if (!tile.HasUnactuatedTile || tile.TileType != ModContent.TileType<MothBloom>())
            return;
        if (Done)
            ForestStory.Give(player, ModContent.ItemType<PaperFox>());
        else if (index == 0 && Child is { Phase: Turn.Wait } child)
            child.NextFlower();
    }

    private void NextFlower()
    {
        NPC.ai[0]++;
        NPC.ai[3] = 0;
        Change(Turn.Run);
    }

    private void Change(Turn turn)
    {
        NPC.ai[1] = (int)turn;
        NPC.ai[2] = 0;
        NPC.netUpdate = true;
    }

    private static bool OnTrail(Player p) => ForestWorld.Online(p) &&
        p.Bottom.X >= (Flowers[^1] - 10) * 16 && p.Bottom.X < (Flowers[0] + 11) * 16 &&
        Math.Abs(p.Bottom.Y - Floor * 16) < 14 * 16;

    private static bool HasRunner()
    {
        foreach (Player p in Main.ActivePlayers)
            if (OnTrail(p))
                return true;
        return false;
    }

    private bool AtFlower(Player p)
    {
        Vector2 d = p.Bottom - At(Goal);
        return ForestWorld.Online(p) && Math.Abs(d.X) <= 44 && Math.Abs(d.Y) <= 20;
    }

    public override void AI()
    {
        slot = NPC.whoAmI;
        if (!ForestStory.Exploring || Done && Phase != Turn.Farewell)
        {
            ForestStory.Remove(NPC);
            return;
        }

        NPC.timeLeft = 300;
        NPC.velocity = Vector2.Zero;
        NPC.ai[2]++;
        if (Main.netMode != NetmodeID.MultiplayerClient && Phase != Turn.Wait)
            Judge();
        NPC.Center = Perch();
        if (Main.netMode != NetmodeID.Server)
            Effects();
    }

    private void Judge()
    {
        if (Phase == Turn.Farewell)
        {
            if (Age >= 210)
                ForestStory.Remove(NPC);
            return;
        }
        if (!HasRunner())
        {
            footprints.Clear();
            NPC.ai[0] = NPC.ai[3] = 0;
            Change(Turn.Wait);
            return;
        }

        switch (Phase)
        {
            case Turn.Run when Age >= Beat * 3:
                Change(Turn.Watch);
                break;
            case Turn.Watch:
                Watch();
                break;
            case Turn.Late or Turn.Caught when Age >= 54:
                // Stop counting if everyone has paused to look around.
                foreach (Player p in Main.ActivePlayers)
                    if (AtFlower(p))
                    {
                        NPC.ai[3] = 1;
                        Change(Turn.Run);
                        break;
                    }
                break;
            case Turn.Bloom when Age >= 46:
                NextFlower();
                break;
        }
    }

    private void Watch()
    {
        // Leave a few ticks for braking and network delay.
        if (Age < 10)
            return;
        if (Age == 10)
        {
            footprints.Clear();
            foreach (Player p in Main.ActivePlayers)
                if (AtFlower(p))
                    footprints.Add((p, p.Bottom));
            if (footprints.Count == 0)
                Change(Turn.Late);
            return;
        }

        // One steady player suffices, even if another moved, died or disconnected.
        for (int i = footprints.Count - 1; i >= 0; i--)
        {
            var (p, feet) = footprints[i];
            if (!ForestWorld.Online(p) || !p.Bottom.WithinRange(feet, 6))
                footprints.RemoveAt(i);
        }
        if (footprints.Count == 0)
            Change(Turn.Caught);
        else if (Age >= 42)
        {
            if (Goal < Flowers.Length - 1)
                Change(Turn.Bloom);
            else
            {
                Change(Turn.Farewell);
                ForestJourney.Finish(ForestBeat.Garden);
                foreach (Player p in Main.ActivePlayers)
                    if (OnTrail(p))
                        ForestStory.Give(p, ModContent.ItemType<PaperFox>());
            }
        }
    }

    internal static int FlowerFrame(int i)
    {
        if (ForestWorld.Fighting)
            return 0;
        if (Done)
            return 4;
        if (Child is not { } c || i > c.Goal)
            return 0;
        if (i < c.Goal || c.Phase is Turn.Bloom or Turn.Farewell)
            return 4;
        return c.Cue switch
        {
            Turn.Run when c.Count == 3 => 2,
            Turn.Watch or Turn.Caught => 3,
            _ => 1
        };
    }
}
