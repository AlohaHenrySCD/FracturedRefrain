using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class StagCrossing : ModSystem
{
    public override void PostUpdateNPCs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !ForestStory.Exploring ||
            !ForestJourney.Reached(ForestBeat.Ferry) || Main.GameUpdateCount % 15 != 0 ||
            ForestStag.Current != null)
            return;
        bool resting = ForestJourney.Reached(ForestBeat.StagSaved);
        if (!resting && ForestJourney.Reached(ForestBeat.Stag))
            return;

        Vector2 at = Feet(resting ? ForestStag.Bed : 958, ForestStag.Road);
        int slot = NPC.NewNPC(new EntitySource_Misc("StagCrossing"), (int)at.X, (int)at.Y,
            ModContent.NPCType<ForestStag>());
        if ((uint)slot < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: slot);
    }
}

public sealed class StagBlessing : ModPlayer
{
    public override void PostUpdateEquips()
    {
        // A visit to an older, already cleansed forest can open the gate
        // without a choice having been made.
        if (!ForestWorld.Active || (ForestJourney.Progress & ForestBeat.Stag) == 0)
            return;
        if (ForestJourney.Reached(ForestBeat.StagSaved))
            Player.endurance += .05f;
        else
            Player.GetDamage(DamageClass.Generic) += .06f;
    }
}

public sealed partial class ForestStag : ModNPC
{
    internal const string Art = "FracturedRefrain/Common/CursedForest/Stag/";
    internal const string Key = "Mods.FracturedRefrain.ForestStag.";
    internal const int Road = Floor - 2, Bed = 924;
    internal static readonly Point[] Lamps = [new(1001, Road), new(911, Road), new(994, 432)];
    private static readonly Color Gold = new(255, 207, 103), Jade = new(110, 255, 214), Rose = new(255, 97, 118);
    private const int WestBank = 911, EastBank = 998;
    private enum Motion { Sleep, Wake, Rush, Stomp, Rain, Leap, Ram, Buck, Canter, Release, Fall, Rest }
    private enum Path { Hunt, Escort, WestLamp, LowKnot, HighKnot, EastLamp, Saddle }

    private Motion Move => (Motion)(int)NPC.ai[0];
    private int Age => (int)NPC.ai[1];
    private Path Route => (Path)(int)NPC.ai[2];
    private ref float Progress => ref NPC.ai[3];
    private Vector2 start, end;
    private byte tempo;
    private int turn, absent;
    private bool finishing;

    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private bool Awake => Move is not (Motion.Sleep or Motion.Rest);
    private bool Fighting => Awake && Move is not (Motion.Fall or Motion.Release);
    private bool Exposed => Fighting && Route == Path.Hunt && Move != Motion.Wake;
    private int Lamp => Route switch { Path.Hunt => 0, Path.WestLamp => 1, Path.EastLamp => 2, _ => -1 };
    private int Broken => Route switch { Path.Hunt or Path.Escort => 0, Path.EastLamp or Path.Saddle => 2, _ => 1 };
    internal static ForestStag Current
    {
        get
        {
            int slot = NPC.FindFirstNPC(ModContent.NPCType<ForestStag>());
            return slot < 0 ? null : Main.npc[slot].ModNPC as ForestStag;
        }
    }
    internal static bool Engaged => ForestStory.Exploring && Current is { Awake: true };

    internal static int Light(int k)
    {
        if (ForestJourney.Reached(ForestBeat.Stag))
            return ForestJourney.Reached(ForestBeat.StagSaved) ? 2 : 0;
        if (Current is not { } stag)
            return 0;
        return stag.Lamp == k ? 1 : (int)stag.Route >= (k == 0 ? 1 : k == 1 ? 3 : 6) ? 2 : 0;
    }

    public override string LocalizationCategory => "ForestStag.NPCs";
    public override string Texture => Art + Name;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MustAlwaysDraw[Type] = NPCID.Sets.NoMultiplayerSmoothingByType[Type] = true;
        NPCID.Sets.NeedsExpertScaling[Type] = NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
    }

    public override void SetDefaults()
    {
        NPC.width = 156;
        NPC.height = 134;
        NPC.aiStyle = -1;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.immortal = NPC.dontTakeDamage = true;
        NPC.chaseable = false;
        NPC.knockBackResist = 0;
        NPC.lifeMax = 104_000;
        NPC.damage = 86;
        NPC.defense = 58;
        NPC.HitSound = SoundID.NPCHit7;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * balance);

    public override bool CheckActive() => false;
    public override bool CanHitNPC(NPC target) => false;
    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
    {
        scale = 1.65f;
        return Exposed ? null : false;
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Authority)
            Begin(ForestJourney.Reached(ForestBeat.StagSaved) ? Motion.Rest : Motion.Sleep, NPC.Bottom);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(start);
        writer.WriteVector2(end);
        writer.Write(tempo);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        start = reader.ReadVector2();
        end = reader.ReadVector2();
        tempo = reader.ReadByte();
        ApplyBody();
    }

    private void ApplyBody()
    {
        NPC.immortal = NPC.dontTakeDamage = !Exposed;
        NPC.chaseable = Exposed;
        NPC.friendly = Move == Motion.Rest;
        NPC.spriteDirection = end.X < start.X && !(Move == Motion.Release && Age >= Impact + 45) ? -1 : 1;
    }

    private void Begin(Motion motion, Vector2 destination)
    {
        start = NPC.Bottom;
        end = destination;
        NPC.ai[0] = (int)motion;
        NPC.ai[1] = 0;
        tempo = (byte)(Route == Path.Hunt
            ? NPC.life <= NPC.lifeMax / 3 ? 2 : NPC.life <= NPC.lifeMax * 2 / 3 ? 1 : 0
            : Broken);
        ApplyBody();
        NPC.netUpdate = true;
        if (!Fighting || motion is Motion.Ram or Motion.Buck or Motion.Canter)
            ClearShots();
    }

    private void SetPath(Path route)
    {
        NPC.ai[2] = (int)route;
        Progress = 0;
        ApplyBody();
        NPC.netUpdate = true;
    }

    private static void Say(string line, Player only = null)
    {
        if (Main.netMode == NetmodeID.Server)
        {
            if (only != null)
                ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Key + line), Gold, only.whoAmI);
            else
                ChatHelper.BroadcastChatMessage(NetworkText.FromKey(Key + line), Gold);
        }
        else
            Main.NewText(Language.GetTextValue(Key + line), Gold);
    }

    internal string Hint => Route switch
    {
        Path.Hunt => "Wake",
        Path.Escort => "Guide",
        Path.WestLamp => "West",
        Path.LowKnot => "Bait",
        Path.HighKnot => "Higher",
        Path.EastLamp => "East",
        _ => "Ride"
    };

    internal static void Act(Player player, byte action)
    {
        int k = action - 40;
        if (!Authority || !ForestStory.Exploring || !ForestJourney.Reached(ForestBeat.Ferry) ||
            ForestJourney.Reached(ForestBeat.Stag) || (uint)k >= Lamps.Length ||
            Current is not { } stag || !ForestWorld.Online(player) || player.CCed || player.noItems)
            return;
        Point lamp = Lamps[k];
        Tile t = Main.tile[lamp.X, lamp.Y - 2];
        if (!player.WithinRange(Feet(lamp.X, lamp.Y - 2), 136) || !t.HasUnactuatedTile ||
            t.TileType != ModContent.TileType<StagBeacon>() || t.TileFrameX / 54 != k ||
            stag.Move is Motion.Fall or Motion.Release or Motion.Rest)
            return;

        if (stag.Move == Motion.Sleep)
            stag.Begin(Motion.Wake, new Vector2(stag.NPC.Bottom.X, Road * 16));
        if (k == 0 && player.controlDown && stag.Route != Path.Hunt)
        {
            stag.SetPath(Path.Hunt);
            stag.Begin(Motion.Wake, new Vector2(stag.NPC.Bottom.X, Road * 16));
            Say("Hunt");
        }
        else if (k == stag.Lamp)
        {
            stag.SetPath(k switch { 0 => Path.Escort, 1 => Path.LowKnot, _ => Path.Saddle });
            Say(stag.Hint);
        }
        else
            Say(stag.Hint, player);
    }

    private static bool Inside(Player p) => p.Center.X >= 895 * 16 && p.Center.X < 1010 * 16 &&
        p.Center.Y >= 396 * 16 && p.Center.Y < 461 * 16;

    private static Player FindTarget(int first)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[(i + first) % Main.maxPlayers];
            if (ForestWorld.Online(p) && Inside(p))
                return p;
        }
        return null;
    }

    public override void AI()
    {
        NPC.timeLeft = 750;
        NPC.velocity = Vector2.Zero;
        if (!ForestStory.Exploring || !ForestJourney.Reached(ForestBeat.Ferry) ||
            ForestJourney.Reached(ForestBeat.Stag) && !ForestJourney.Reached(ForestBeat.StagSaved))
        {
            if (Authority)
            {
                ClearShots();
                ForestStory.Remove(NPC);
            }
            return;
        }
        if (Age < Duration)
            NPC.ai[1]++;
        NPC.Bottom = Position(Age);
        if (Move == Motion.Release && Age >= Impact + 45)
            NPC.spriteDirection = 1;
        if (Main.netMode != NetmodeID.Server)
            Effects();

        if (!Authority)
        {
            // Animate the firefly and the ring between NPC snapshots. Only
            // the authority can lock a target or advance the encounter.
            if (Fighting)
                FollowTrail();
            return;
        }
        if (Move == Motion.Rest)
            return;
        if (Move is Motion.Fall or Motion.Release)
        {
            if (Age >= Duration && !finishing)
            {
                finishing = true;
                if (Move == Motion.Release)
                {
                    ForestJourney.Finish(ForestBeat.Stag | ForestBeat.StagSaved);
                    Say("Saved");
                    NPC.life = NPC.lifeMax;
                    Begin(Motion.Rest, NPC.Bottom);
                }
                else
                {
                    NPC.immortal = NPC.dontTakeDamage = false;
                    NPC.life = 0;
                    NPC.checkDead();
                    NPC.netUpdate = true;
                }
            }
            return;
        }
        Player player = FindTarget(NPC.target);
        if (player == null)
        {
            if (Move != Motion.Sleep && ++absent >= 60)
            {
                // A wipe keeps the team's lanterns and the escort's position.
                // There is no partial health carryover on the hunting route.
                NPC.life = NPC.lifeMax;
                NPC.Bottom = Feet(958, Road);
                Begin(Motion.Sleep, NPC.Bottom);
            }
            return;
        }
        absent = 0;
        NPC.target = player.whoAmI;
        if (Move == Motion.Sleep)
        {
            Begin(Motion.Wake, NPC.Bottom);
            Say(Hint);
            return;
        }

        if (FollowTrail())
            return;
        // Normal NPCs incur 30 frames of network debt per update. Leave
        // headroom for immediate pose changes and lamp interactions.
        if (Age % 40 == 0 && NPC.netSpam == 0)
            NPC.netUpdate = true;
        if (Age < Duration)
            Attack(player);
        else
            Next(player);
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Move is Motion.Leap or Motion.Rush && Age >= Impact)
            modifiers.FinalDamage *= 1.35f;
    }

    public override bool CheckDead()
    {
        if (finishing)
            return true;
        NPC.life = 1;
        if (Authority && Exposed)
            Begin(Motion.Fall, Feet((int)NPC.Bottom.X / 16, Road));
        else
            NPC.immortal = NPC.dontTakeDamage = true;
        return false;
    }

    public override void OnKill()
    {
        if (!Authority || !finishing || Move != Motion.Fall)
            return;
        ForestJourney.Finish(ForestBeat.Stag);
        Say("Slain");
    }
}
