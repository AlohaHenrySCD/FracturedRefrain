using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

[AutoloadBossHead]
public sealed partial class HangingMan : ModNPC
{
    private enum Act { Lift, Approach, Pull, Pierce, Struggle, Fall, Farewell, Gather, Gaze, Weave, Tide, Inversion, Sweep }
    private Act Move => (Act)(int)NPC.ai[0];
    private int Age => (int)NPC.ai[1];
    private int Phase { get => (int)NPC.ai[2]; set => NPC.ai[2] = value; }
    internal int Stage => Phase;
    internal bool Quiet => Move == Act.Farewell || Move == Act.Fall && Age is >= Impact - 10 and < Reclaim;
    internal bool Reclaimed => Phase == 3 && (Move != Act.Fall || Age >= Reclaim);
    internal float Daybreak => Move switch
    {
        Act.Fall => Ease((Age - Impact) / 48f) * (1 - Ease((Age - Reclaim + 18) / 23f)),
        Act.Farewell => Ease((Age - Impact) / 30f),
        _ => 0
    };
    private float Encounter => NPC.ai[3];

    // The server picks both ends once. Even the return stroke never follows a moving target.
    private Vector2 start, end;
    private bool finishing;
    private uint animationTick = uint.MaxValue;
    private bool Exposed => Move is not (Act.Lift or Act.Struggle or Act.Fall or Act.Farewell);
    // The grasping hand left two ribs around his heart. They open on each
    // recovery, including the pause at the end of the return stroke.
    private int OpenAt => Move == Act.Pull ? Rest : Duration - 32;
    private bool Guarded => Phase == 3 && Exposed && (Move == Act.Approach || Age < OpenAt);
    private int Warning => Phase switch { 1 => 45, 2 => 36, _ => 30 };
    private int Turn => Warning + (Phase == 3 ? 22 : 27);
    private int Return => Turn + 8;
    private int Rest => Return + (Phase == 3 ? 27 : 33);
    private const int Pursuit = 30;
    private static int ApproachTime(float distance) => Math.Clamp((int)(distance / 34) + 10, 16, 56);
    private int WaveGap => Phase switch { 1 => 46, 2 => 39, _ => 34 };
    private int ThornDelay => Phase switch { 1 => 42, 2 => 35, _ => 30 };
    private int EyeDelay => Phase switch { 1 => 56, 2 => 50, _ => 46 };
    private int GateDelay => Phase switch { 1 => 46, 2 => 40, _ => 35 };
    private int GateGap => Phase switch { 1 => 74, 2 => 62, _ => 55 };
    private int LastGate => Phase == 3 ? 2 : 1;
    private const int Impact = 56, Reclaim = 163, LiftEnd = 116, FarewellEnd = 92;
    private int Duration => Move switch
    {
        Act.Lift => LiftEnd,
        Act.Approach => ApproachTime(Vector2.Distance(start, end)),
        Act.Pull => Rest + 31,
        // Finish the dangerous part of a volley before drawing the next card.
        Act.Pierce => WaveGap * 2 + ThornDelay + (Phase > 1 ? 9 : 0) + ForestThorn.Lifetime,
        Act.Gaze => WaveGap * 2 + EyeDelay + ForestEye.Beam + 6,
        Act.Sweep => GateGap * LastGate + GateDelay + ForestGate.Pass + 5,
        Act.Gather => 121,
        Act.Weave => ForestBud.Lifetime,
        Act.Tide => 176,
        Act.Inversion => ForestPassageRoots.Recede + 2,
        Act.Struggle => 125,
        Act.Fall => Reclaim + 55,
        _ => FarewellEnd
    };

    internal const string Art = "FracturedRefrain/Common/CursedForest/Battle/";
    public override string Texture => Art + nameof(HangingMan);
    public override string LocalizationCategory => "ForestBattle.NPCs";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.NoMultiplayerSmoothingByType[Type] = true;
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
    }

    public override void SetDefaults()
    {
        NPC.width = 70;
        NPC.height = 116;
        NPC.aiStyle = -1;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.lavaImmune = true;
        NPC.immortal = NPC.dontTakeDamage = true;
        NPC.knockBackResist = 0;
        NPC.lifeMax = 400_000;
        NPC.defense = 72;
        NPC.damage = 112;
        NPC.HitSound = SoundID.NPCHit7;
        NPC.BossBar = ModContent.GetInstance<BranchboundBar>();
        if (!Main.dedServ)
            Music = ForestScore.Battle;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * balance);

    public override void BossHeadSlot(ref int index)
    {
        if (!ShowBar)
            index = -1;
    }

    public override bool CheckActive() => false;
    public override void BossLoot(ref int potionType) => potionType = ItemID.SuperHealingPotion;

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC.ai[3] = (Main.GameUpdateCount % 8_000_000) + 1;
        Phase = 1;
        Begin(Act.Lift, NPC.Center - Vector2.UnitY * 346);
        Say("Awake");
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(start);
        writer.WriteVector2(end);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        start = reader.ReadVector2();
        end = reader.ReadVector2();
        NPC.immortal = NPC.dontTakeDamage = !Exposed;
    }

    private void Begin(Act move, Vector2 destination)
    {
        start = NPC.Center;
        end = destination;
        NPC.ai[0] = (int)move;
        NPC.ai[1] = 0;
        NPC.immortal = NPC.dontTakeDamage = !Exposed;
        if (!Exposed)
            ClearAttacks();
        NPC.netUpdate = true;
    }

    private static void Say(string line)
    {
        string key = $"Mods.FracturedRefrain.ForestBattle.{line}";
        Color ink = new(255, 199, 140);
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key), ink);
        else
            Main.NewText(Language.GetTextValue(key), ink);
    }

    // A player beyond the warning line is still alive until the curse kills them.
    private static Player FindPlayer(int first)
    {
        Player outside = null;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[(first + i) % Main.maxPlayers];
            if (!ForestWorld.Online(p))
                continue;
            if (ForestMap.InArena(p.Center))
                return p;
            outside ??= p;
        }
        return outside;
    }

    private static Vector2 Air(Vector2 p) => Vector2.Clamp(p,
        new Vector2(ForestMap.West + 5, ForestMap.Sky + 5) * 16,
        new Vector2(ForestMap.East - 5, ForestMap.Floor - 4) * 16);

    private Vector2 Landing()
    {
        int origin = Math.Min((int)NPC.Center.X / 16, ForestMap.TunnelLeft - 4);
        // The plea and dropped mask need a dry spot, even above a pool.
        for (int i = 0; i <= 32; i++)
        {
            int x = origin + (i + 1) / 2 * (i % 2 == 0 ? 1 : -1);
            for (int y = ForestMap.Floor - 8; y <= ForestMap.Floor; y++)
                if (WorldGen.SolidTile(x, y))
                    return ForestMap.Feet(x, y) - Vector2.UnitY * (NPC.height / 2);
        }
        return ForestMap.Feet(origin, ForestMap.Floor - 2) - Vector2.UnitY * (NPC.height / 2);
    }

    private void ClearAttacks()
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is ForestHazard && p.ai[0] == NPC.whoAmI && p.ai[1] == Encounter)
                p.Kill();
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is ForestBud bud && npc.ai[0] == NPC.whoAmI && npc.ai[1] == Encounter)
                bud.Release();
    }

    internal static bool Holds(int slot, float encounter) => ForestWorld.Fighting && (uint)slot < Main.maxNPCs &&
        Main.npc[slot] is { active: true, ModNPC: HangingMan boss } && boss.Exposed && boss.Encounter == encounter;

    private static float Ease(float t) => MathHelper.SmoothStep(0, 1, Math.Clamp(t, 0, 1));

    private Vector2 Swing(float t)
    {
        Vector2 position = Vector2.Lerp(end, start, .87f * t);
        float sag = Math.Min(102, Math.Max(0, (ForestMap.Floor - 4) * 16 - Math.Max(start.Y, end.Y)));
        return position + Vector2.UnitY * (MathF.Sin(t * MathF.PI) * sag);
    }

    private Vector2 PositionAt(int t)
    {
        t = Math.Max(0, t);
        switch (Move)
        {
            case Act.Lift:
                return Vector2.Lerp(start, end, .10f * Ease(t / 52f) + .90f * Ease((t - 52) / 32f))
                    - Vector2.UnitY * (42 * Ease((t - 52) / 32f) * (1 - Ease((t - 84) / 32f)));
            case Act.Approach:
                return Vector2.Lerp(start, end, Ease(t / (float)Duration));
            case Act.Pull:
                if (t <= Turn)
                    return Vector2.Lerp(start, end, Ease((t - Warning) / (float)(Turn - Warning)));
                return Swing(Ease((t - Return) / (float)(Rest - Return)));
            case Act.Gather:
                return Vector2.Lerp(start, end, Ease(t / 39f));
            case Act.Inversion:
                Vector2 gate = ForestPassageRoots.Point(end, -ForestPassageRoots.Run * NPC.spriteDirection);
                return t < ForestPassageRoots.Rush
                    ? Vector2.Lerp(start, gate, Ease(t / 45f))
                    : ForestPassageRoots.Point(end, ForestPassageRoots.Distance(t) * NPC.spriteDirection);
            case Act.Pierce:
            case Act.Gaze:
            case Act.Tide:
            case Act.Weave:
            case Act.Sweep:
                // These two anchors are refreshed between sweeps, never during damaging movement.
                int since = t - Math.Max(0, (Age - 1) / Pursuit) * Pursuit;
                float sweep = Math.Clamp(since / (float)Pursuit, 0, 1);
                return Air(Vector2.Lerp(start, end, MathHelper.Lerp(sweep, Ease(sweep), .42f)));
            case Act.Struggle:
                return Air(start + new Vector2(7 * MathF.Sin(t * .95f), 45 * MathF.Sin(t * .027f)));
            default:
                float drop = Math.Min(1, t / (float)Impact);
                float rise = Move == Act.Fall ? Ease((t - Reclaim) / 34f) : 0;
                return Vector2.Lerp(start, end, drop * drop) - Vector2.UnitY * (422 * rise);
        }
    }

    private void Animate()
    {
        if (Age < Duration)
            NPC.ai[1]++;
        NPC.Center = PositionAt(Age);
        if (Main.netMode != NetmodeID.Server)
            Effects();
    }

    // A client can skip NPC.UpdateNPC entirely for an unloaded section.
    // Keep the performance running there as well, once per local world tick.
    internal void AnimateClient()
    {
        if (animationTick == Main.GameUpdateCount)
            return;
        animationTick = Main.GameUpdateCount;
        Animate();
    }

    public override void AI()
    {
        NPC.timeLeft = 750;
        NPC.velocity = Vector2.Zero;
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            AnimateClient();
            return;
        }
        Animate();

        if (Move == Act.Farewell)
        {
            if (Age >= FarewellEnd && !finishing)
            {
                finishing = true;
                NPC.immortal = NPC.dontTakeDamage = false;
                NPC.life = 0;
                NPC.checkDead();
                NPC.netUpdate = true;
            }
            return;
        }

        Player target = FindPlayer(NPC.target);
        if (!ForestWorld.Active || !ForestWorld.Fighting || target == null)
        {
            ClearAttacks();
            NPC.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
            return;
        }
        NPC.target = target.whoAmI;
        if (Exposed && Phase < 3 && NPC.life <= NextThreshold)
        {
            EnterNextPhase();
            return;
        }

        if (Move == Act.Struggle && Age == 50)
            Say("Pain");
        if (Move == Act.Struggle && Age == 86)
            Say("BreakOut");
        if (Move == Act.Fall && Age == Impact + 22)
            Say("Plea");
        if (Move == Act.Fall && Age == Reclaim + 16)
            Say("Heart");
        if (Exposed && Age < Duration && Age % Pursuit == 0)
        {
            if (Move is Act.Pierce or Act.Gaze or Act.Weave or Act.Tide or Act.Sweep)
            {
                start = NPC.Center;
                end = Orbit(target, NPC.spriteDirection, Age / Pursuit);
            }
            NPC.netUpdate = true;
        }
        if (Age < Duration)
            AttackTick(target);
        else if (Move == Act.Approach)
            LockPull(target);
        else
            NextAttack(target);
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Move switch
    {
        Act.Pull => (Age > Warning && Age <= Turn) || (Age > Return && Age < Rest),
        Act.Inversion => Age > ForestPassageRoots.Rush && Age <= ForestPassageRoots.Arrive,
        _ => false
    };

    private int NextThreshold => NPC.lifeMax / 5 * (Phase == 1 ? 3 : 1);

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Guarded)
            modifiers.FinalDamage *= .48f;
        else if (Move == Act.Pull && Age >= Rest)
            modifiers.FinalDamage *= 1.3f;
        if (Phase < 3)
            modifiers.SetMaxDamage(Math.Max(1, NPC.life - NextThreshold));
    }

    private void EnterNextPhase()
    {
        // Two clients can land the threshold hit before either receives the new phase.
        NPC.life = NextThreshold;
        Phase++;
        round = 0;
        if (Phase == 2)
        {
            Begin(Act.Struggle, NPC.Center);
            Say("Hurt");
        }
        else
        {
            NPC.spriteDirection = Main.player[NPC.target].Center.X < NPC.Center.X ? -1 : 1;
            Begin(Act.Fall, Landing());
        }
    }

    public override bool CheckDead()
    {
        if (finishing)
            return true;
        NPC.life = 1;
        NPC.dontTakeDamage = NPC.immortal = true;
        if (Main.netMode != NetmodeID.MultiplayerClient && Exposed && FindPlayer(NPC.target) != null)
        {
            if (Phase < 3)
            {
                // Simultaneous hits can arrive before the first invulnerability update.
                EnterNextPhase();
            }
            else
                Begin(Act.Farewell, Landing());
        }
        return false;
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        ClearAttacks();
        ForestWorld.BossDefeated();
    }
}
