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

public sealed partial class HangingMan : ModNPC
{
    private enum Act { Lift, Approach, Pull, Pierce, Struggle, Fall, Farewell }
    private Act Move => (Act)(int)NPC.ai[0];
    private int Age => (int)NPC.ai[1];
    private int Phase { get => (int)NPC.ai[2]; set => NPC.ai[2] = value; }
    private float Encounter => NPC.ai[3];

    // The server picks both ends once. Even the return stroke never follows a moving target.
    private Vector2 start, end;
    private int round; // server only
    private bool finishing;
    private bool Exposed => Move is Act.Pull or Act.Approach or Act.Pierce;
    private int Warning => Phase switch { 1 => 64, 2 => 54, _ => 46 };
    private int Turn => Warning + (Phase == 3 ? 27 : 32);
    private int Return => Turn + 12;
    private int Rest => Return + (Phase == 3 ? 33 : 40);
    private int WaveGap => Phase switch { 1 => 78, 2 => 65, _ => 46 };
    private int WaveCount => Phase == 1 ? 2 : 3;
    private const int Impact = 56, Reclaim = 163, LiftEnd = 116, FarewellEnd = 92;
    private int Duration => Move switch
    {
        Act.Lift => LiftEnd,
        Act.Approach => Math.Clamp((int)(Vector2.Distance(start, end) / 20) + 24, 36, 100),
        Act.Pull => Rest + (Phase == 3 ? 32 : 52),
        Act.Pierce => (WaveCount - 1) * WaveGap + 102,
        Act.Struggle => 125,
        Act.Fall => Reclaim + 55,
        _ => FarewellEnd
    };

    public override string Texture => $"Terraria/Images/NPC_{NPCID.CultistBoss}";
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
        NPC.width = 56;
        NPC.height = 90;
        NPC.aiStyle = -1;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.lavaImmune = true;
        NPC.immortal = NPC.dontTakeDamage = true;
        NPC.knockBackResist = 0;
        NPC.lifeMax = 260_000;
        NPC.defense = 72;
        NPC.damage = 108;
        NPC.HitSound = SoundID.NPCHit7;
        if (Main.netMode != NetmodeID.Server)
            Music = MusicID.Boss4;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * balance);

    public override void BossHeadSlot(ref int index) =>
        index = Move == Act.Lift && Age < 56 ? -1 : NPCID.Sets.BossHeadTextures[NPCID.CultistBoss];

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
            ClearThorns();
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

    private void Approach(Player target)
    {
        NPC.target = target.whoAmI;
        int side = round % 2 == 0 ? 1 : -1;
        Vector2 at = target.Center + new Vector2(side * 420, -190);
        if (at.X < (ForestMap.West + 5) * 16 || at.X > (ForestMap.East - 5) * 16)
            at.X = target.Center.X - side * 420;
        NPC.spriteDirection = target.Center.X < at.X ? -1 : 1;
        Begin(Act.Approach, Air(at));
    }

    private void LockPull(Player target)
    {
        Vector2 aim = target.Center + target.velocity * 12 - NPC.Center;
        Vector2 dir = aim.SafeNormalize(Vector2.UnitX);
        Vector2 to = Air(NPC.Center + dir * Math.Clamp(aim.Length() + 330, 470, 900));
        if (Vector2.DistanceSquared(to, NPC.Center) < 140 * 140)
            to = Air(NPC.Center - dir * 460);
        Begin(Act.Pull, to);
        if (Phase == 3)
            Thorns(0);
    }

    // Nearby partners share one set of gaps between the three parallel branches.
    private void Thorns(int wave)
    {
        bool weave = Phase >= 2 && wave == 1;
        float angle = wave switch { 0 => -.62f, 1 => 1.21f, _ => .48f };
        Vector2 axis = angle.ToRotationVector2();
        if (round % 2 != 0)
            axis.X *= -1;
        Vector2 normal = new(-axis.Y, axis.X);
        Vector2? first = null;
        foreach (Player p in Main.ActivePlayers)
        {
            if (!ForestWorld.Online(p) || !ForestMap.InArena(p.Center))
                continue;
            Vector2 mark = p.Center + p.velocity * 9;
            if (first is { } other && mark.WithinRange(other, weave ? 620 : 150))
                continue;
            first ??= mark;
            int count = weave ? 1 : 0;
            for (int lane = -count; lane <= count; lane++)
            {
                Vector2 center = mark + normal * (lane * 222);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), center, axis,
                    ModContent.ProjectileType<ForestThorn>(), 50, 0f, Main.myPlayer,
                    NPC.whoAmI, Encounter, -(Phase == 1 ? 64 : 50));
            }
        }
    }

    private void ClearThorns()
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is ForestThorn && p.ai[0] == NPC.whoAmI && p.ai[1] == Encounter)
                p.Kill();
    }

    internal bool HoldsThorns(float encounter) => ForestWorld.Fighting && Exposed && Encounter == encounter;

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
            case Act.Pierce:
                return start + Vector2.UnitY * (10 * MathF.Sin(t * .055f));
            case Act.Struggle:
                return Air(start + new Vector2(7 * MathF.Sin(t * .95f), 45 * MathF.Sin(t * .027f)));
            default:
                float drop = Math.Min(1, t / (float)Impact);
                float rise = Move == Act.Fall ? Ease((t - Reclaim) / 34f) : 0;
                return Vector2.Lerp(start, end, drop * drop) - Vector2.UnitY * (422 * rise);
        }
    }

    public override void AI()
    {
        NPC.timeLeft = 750;
        NPC.velocity = Vector2.Zero;
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (Age < Duration)
            NPC.ai[1]++;
        NPC.Center = PositionAt(Age);
        if (Main.netMode != NetmodeID.Server)
            Effects();
        if (!authority)
            return;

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
            ClearThorns();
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
        if (Move == Act.Fall && Age == Impact + 22)
            Say("Plea");
        if (Move == Act.Pierce && Age % WaveGap == 0 && Age / WaveGap < WaveCount)
            Thorns(Age / WaveGap);
        // A remote client can skip NPC ticks while the old target's map section is unloaded.
        if (Move == Act.Approach && Age % 24 == 0)
            NPC.netUpdate = true;
        if (Age < Duration)
            return;
        switch (Move)
        {
            case Act.Approach:
                LockPull(target);
                break;
            case Act.Pull:
                Begin(Act.Pierce, NPC.Center);
                Thorns(0);
                break;
            case Act.Pierce:
                round++;
                Approach(FindPlayer(NPC.target + 1));
                break;
            default:
                Approach(target);
                break;
        }
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        Move == Act.Pull && ((Age > Warning && Age <= Turn) || (Age > Return && Age < Rest));

    private int NextThreshold => NPC.lifeMax / 5 * (Phase == 1 ? 3 : 1);

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        if (Move == Act.Pull && Age >= Rest)
            modifiers.FinalDamage *= 1.3f;
        if (Phase < 3)
            modifiers.SetMaxDamage(Math.Max(1, NPC.life - NextThreshold));
    }

    private void EnterNextPhase()
    {
        Phase++;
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
                NPC.life = NextThreshold;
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
        ClearThorns();
        ForestWorld.BossDefeated();
    }
}
