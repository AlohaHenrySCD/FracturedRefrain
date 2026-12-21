using System;
using System.IO;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Content.NPCs.Bosses.UndyingWyrms;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems;

internal enum WyrmBattleState : byte { IntroRitual, Combat, CasketTransition, FinalCollapse }

internal enum WyrmAttack : byte
{
    Hunt, Intercept, Breath, Triangle, Frenzy, Scissors, Ambush, BloodSeal,
    Inferno, CinderCorridor, Phantoms, Spiral, Rift, Elegy, Reunion
}

public sealed class UndyingWyrmsWorldSystem : ModSystem
{
    internal const int CasketDuration = 1200;
    private const int CollapseDuration = 90;
    private const int BreathFireTick = 42;
    private const int ReunionSpacing = 52;
    private const string Key = nameof(DownedUndyingWyrms);
    public static bool DownedUndyingWyrms { get; private set; }
    internal static UndyingWyrmsWorldSystem Current => ModContent.GetInstance<UndyingWyrmsWorldSystem>();

    // The roster is server-only. Clients render snapshots from each NPC, even on late join.
    private readonly int[] indices = new int[3];
    private readonly int[] casketTimer = new int[3];
    private int battleId, nextId, downMask, pendingDownMask, despawnGraceTimer;
    private int cycleTimer, round, attackEpoch, wardTimer, lockedTargetPlayer, interceptCooldown;
    private Vector2 lockedAnchorPos;
    private WyrmAttack activeAttack;
    private bool sync, interrupted;
    private int DirectorPhase => downMask switch { 0 => 3, 1 or 2 or 4 => 2, _ => 1 };
    internal bool VictoryCommitted { get; private set; }
    internal bool IsFinisher(UndyingWyrmBase d) =>
        VictoryCommitted && stateTimer >= CollapseDuration && battleId != 0 && Dragon(0) == d && !d.SuppressLoot;
    private readonly WyrmAttack[] previous = new WyrmAttack[7];
    private int seenComboMask, recoveryTimer, stateTimer, minimumEpoch;
    private bool overloadActive, reunionPending, sealValid, portalSucceeded;
    private int sealExit;
    private WyrmBattleState battleState;
    internal int AttackEpoch => attackEpoch;
    internal int BattleId => battleId;
    internal int MinimumEpoch => minimumEpoch;

    internal void ObserveEpoch(int id, int minimum)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || id < battleId)
            return;
        minimumEpoch = id == battleId ? Math.Max(minimum, minimumEpoch) : minimum;
        battleId = id;
    }

    internal bool ValidHazard(int id, int epoch)
    {
        // New shots can precede the NPC packet. A canceled epoch must never become valid again.
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return id > battleId || id == battleId && epoch >= minimumEpoch;
        return id == battleId && battleId != 0 && !VictoryCommitted && pendingDownMask == 0 &&
            epoch >= minimumEpoch && battleState == WyrmBattleState.Combat;
    }

    public override void Load()
    {
        if (!Main.dedServ)
            SkyManager.Instance[UndyingWyrmsSky.Key] = new UndyingWyrmsSky();
    }

    public override void Unload()
    {
        if (!Main.dedServ && SkyManager.Instance[UndyingWyrmsSky.Key] is UndyingWyrmsSky sky)
        {
            sky.Deactivate();
            sky.Reset();
        }
        WyrmArt.ClearCache();
    }

    public override void ClearWorld()
    {
        DownedUndyingWyrms = VictoryCommitted = false;
        battleId = nextId = minimumEpoch = 0;
        Array.Fill(indices, -1);
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (DownedUndyingWyrms)
            tag[Key] = true;
    }

    public override void LoadWorldData(TagCompound tag) => DownedUndyingWyrms = tag.GetBool(Key);
    public override void NetSend(BinaryWriter writer) => writer.Write(DownedUndyingWyrms);
    public override void NetReceive(BinaryReader reader) => DownedUndyingWyrms = reader.ReadBoolean();

    internal static void RecordKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || DownedUndyingWyrms)
            return;
        DownedUndyingWyrms = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private UndyingWyrmBase Dragon(int slot)
    {
        int index = indices[slot];
        return index >= 0 && Main.npc[index] is { active: true, ModNPC: UndyingWyrmBase d }
            && d.BattleId == battleId && d.Slot == slot ? d : null;
    }

    internal static void Remove(NPC npc)
    {
        npc.life = 0;
        npc.active = false;
        npc.netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
    }

    internal void Awaken(UndyingWyrmBase first)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (!first.NPC.HasValidTarget)
            first.NPC.TargetClosest(false);
        if (battleId != 0 || first.Slot != 0 ||
            first.NPC.HasValidTarget && Main.player[first.NPC.target].Center.ToTileCoordinates().Y > Main.worldSurface)
        {
            Remove(first.NPC);
            return;
        }
        battleId = ++nextId;
        VictoryCommitted = interrupted = false;
        downMask = pendingDownMask = wardTimer = interceptCooldown = despawnGraceTimer = 0;
        attackEpoch = minimumEpoch = round = cycleTimer = recoveryTimer = seenComboMask = 0;
        overloadActive = reunionPending = false;
        battleState = WyrmBattleState.IntroRitual;
        stateTimer = -1;
        activeAttack = WyrmAttack.Hunt;
        Array.Clear(casketTimer);
        Array.Fill(indices, -1);
        first.BattleId = battleId;
        indices[0] = first.NPC.whoAmI;
        lockedTargetPlayer = first.NPC.target;
        Vector2 center = first.NPC.HasValidTarget ? Main.player[lockedTargetPlayer].Center : first.NPC.Center;
        for (int i = 1; i < 3; i++)
        {
            int type = i == 1 ? ModContent.NPCType<BlightWyrm>() : ModContent.NPCType<WeaveWyrm>();
            int id = NPC.NewNPC(first.NPC.GetSource_FromAI(), (int)center.X + (i == 1 ? -500 : 500),
                (int)center.Y - 210, type, Target: lockedTargetPlayer);
            if (id == Main.maxNPCs)
            {
                EndBattle(false);
                return;
            }
            indices[i] = id;
            ((UndyingWyrmBase)Main.npc[id].ModNPC).BattleId = battleId;
            Main.npc[id].netUpdate = true;
        }
        lockedAnchorPos = center;
        for (int i = 0; i < 3; i++)
        {
            var d = Dragon(i);
            d.Teleport(RitualPoint(center, i));
            d.NPC.damage = 0;
        }
        sync = true;
    }

    private static Vector2 RitualPoint(Vector2 center, int i) =>
        center + (i == 0 ? new Vector2(0, -420) : new Vector2(i == 1 ? -370 : 370, -170));

    internal void RegisterPendingDown(UndyingWyrmBase dragon)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && !VictoryCommitted && !Down(dragon.Slot) &&
            battleState != WyrmBattleState.IntroRitual && Dragon(dragon.Slot) == dragon)
            pendingDownMask |= 1 << dragon.Slot;
    }

    private static void ClearHazards()
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is WyrmHazard)
                p.Kill();
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is WeaveWardOrb)
                Remove(n);
    }

    private void EndBattle(bool victory)
    {
        VictoryCommitted = victory;
        ClearHazards();
        var finisher = Dragon(0);
        for (int i = victory ? 1 : 0; i < 3; i++)
        {
            var d = Dragon(i);
            if (d == null)
                continue;
            if (victory)
                for (int p = 0; p < Main.maxPlayers; p++)
                    finisher.NPC.playerInteraction[p] |= d.NPC.playerInteraction[p];
            d.SuppressLoot = true;
            Remove(d.NPC);
        }
        if (victory)
        {
            finisher.NPC.dontTakeDamage = false;
            finisher.NPC.StrikeInstantKill();
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: finisher.NPC.whoAmI);
        }
        battleId = 0;
    }

    private bool Down(int i) => (downMask & (1 << i)) != 0;

    private void Interrupt(WyrmBattleState state)
    {
        minimumEpoch = ++attackEpoch;
        battleState = state;
        stateTimer = recoveryTimer = cycleTimer = wardTimer = interceptCooldown = 0;
        interrupted = overloadActive = reunionPending = false;
        sync = true;
        ClearHazards();
        for (int i = 0; i < 3; i++)
        {
            var d = Dragon(i);
            d.ClearWard();
            d.ResetPose();
            d.NPC.damage = 0;
            d.NPC.velocity *= .25f;
        }
    }

    // Commit the whole frame first. A new casket never loses a tick on the frame it was created.
    private void CommitDeaths()
    {
        int added = pendingDownMask & ~downMask;
        pendingDownMask = 0;
        downMask |= added;
        if (downMask == 7)
        {
            VictoryCommitted = true;
            lockedAnchorPos = (Dragon(0).NPC.Center + Dragon(1).NPC.Center + Dragon(2).NPC.Center) / 3;
            Interrupt(WyrmBattleState.FinalCollapse);
            Array.Clear(casketTimer);
            return;
        }
        int revived = 0;
        for (int i = 0; i < 3; i++)
        {
            if (!Down(i))
                continue;
            if ((added & (1 << i)) != 0)
            {
                casketTimer[i] = CasketDuration;
                continue;
            }
            int remaining = --casketTimer[i];
            sync |= remaining is 300 or 40;
            if (remaining > 0)
                continue;
            if (revived == 0)
                Interrupt(WyrmBattleState.Combat);
            downMask &= ~(1 << i);
            NPC n = Dragon(i).NPC;
            n.life = n.lifeMax;
            n.dontTakeDamage = false;
            n.netUpdate = true;
            int delay = 18 + revived++ * (UndyingShockwave.ActiveDuration + 4);
            Shot<UndyingShockwave>(i, n.Center, Vector2.Zero, 30, delay, i);
            recoveryTimer = delay + UndyingShockwave.ActiveDuration + 1;
        }
        // A simultaneous revival already interrupted the attack and owns the shockwave recovery.
        if (revived > 0)
            reunionPending = revived == 2;
        else if (added != 0)
            Interrupt(WyrmBattleState.CasketTransition);

        overloadActive = false;
        for (int i = 0; i < 3; i++)
            overloadActive |= Down(i) && casketTimer[i] is > 0 and <= 300;
    }

    private bool InBattle(Player player)
    {
        if (!player.active || player.dead || player.ghost)
            return false;
        for (int i = 0; i < 3; i++)
            if (player.WithinRange(Dragon(i).NPC.Center, 5200))
                return true;
        return false;
    }

    private Player NextPlayer(int after)
    {
        for (int i = 1; i <= Main.maxPlayers; i++)
        {
            Player player = Main.player[(after + i) % Main.maxPlayers];
            if (InBattle(player))
                return player;
        }
        return null;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || battleId == 0)
            return;
        for (int i = 0; i < 3; i++)
            if (Dragon(i) == null)
            {
                EndBattle(false);
                return;
            }

        stateTimer++;
        if (!VictoryCommitted)
            CommitDeaths();
        if (VictoryCommitted)
        {
            // Victory is irrevocable. No targeting, retreat, or resurrection while the souls converge.
            if (stateTimer >= CollapseDuration)
            {
                EndBattle(true);
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                NPC n = Dragon(i).NPC;
                n.velocity = (lockedAnchorPos - n.Center) / Math.Max(1, 66 - stateTimer);
            }
            sync |= stateTimer is 18 or 36 or 54 or 66 or 82 or 89;
            Publish();
            return;
        }

        Player target = Main.player[lockedTargetPlayer];
        if (!InBattle(target))
        {
            target = NextPlayer(lockedTargetPlayer);
            if (target == null)
            {
                if (++despawnGraceTimer == 1)
                {
                    minimumEpoch = ++attackEpoch;
                    ClearHazards();
                    recoveryTimer = cycleTimer = 0;
                    reunionPending = false;
                    sync = true;
                }
                if (despawnGraceTimer >= 180)
                {
                    EndBattle(false);
                    return;
                }
                for (int i = 0; i < 3; i++)
                {
                    Dragon(i).ResetPose();
                    Dragon(i).NPC.velocity *= .88f;
                    Dragon(i).NPC.damage = 0;
                }
                Publish();
                return;
            }
            lockedTargetPlayer = target.whoAmI;
            sync = true;
        }
        despawnGraceTimer = 0;
        if (battleState == WyrmBattleState.IntroRitual && stateTimer < 120)
        {
            for (int i = 0; i < 3; i++)
            {
                var d = Dragon(i);
                d.NPC.damage = 0;
                d.NPC.target = target.whoAmI;
                if (stateTimer >= 40 + 20 * i)
                    d.Glide(target.Center + RestOffset(i), 22);
            }
            sync |= stateTimer is 40 or 60 or 80 or 95;
            Publish();
            return;
        }
        if ((battleState == WyrmBattleState.CasketTransition && stateTimer < 45) || recoveryTimer > 0)
        {
            if (recoveryTimer > 0)
                recoveryTimer--;
            for (int i = 0; i < 3; i++)
            {
                var d = Dragon(i);
                d.ResetPose();
                d.NPC.damage = 0;
                d.Glide(target.Center + RestOffset(i), 18);
            }
            Publish();
            return;
        }
        if (battleState != WyrmBattleState.Combat)
        {
            battleState = WyrmBattleState.Combat;
            stateTimer = 0;
            sync = true;
        }
        if (cycleTimer == 0)
        {
            if (round > 0)
                target = NextPlayer(lockedTargetPlayer);
            Start(reunionPending ? WyrmAttack.Reunion : ChooseAttack(), target);
            reunionPending = false;
            round++;
        }
        if (DirectorPhase == 3)
        {
            if (++wardTimer >= 450)
            {
                wardTimer = 0;
                WeaveWardOrb.Launch(Dragon(2), Dragon(0), Dragon(1));
            }
            if (interceptCooldown > 0)
                interceptCooldown--;
            if (interceptCooldown == 0 && (round > 1 || cycleTimer >= 86) && (activeAttack == WyrmAttack.Breath ||
                activeAttack == WyrmAttack.Hunt && (cycleTimer < 24 || cycleTimer >= 86)))
            {
                foreach (Player p in Main.ActivePlayers)
                    if (InBattle(p) && p.WithinRange(Dragon(2).NPC.Center, 420))
                    {
                        // Interception precedes Direct, so the firing tick still needs a replacement volley.
                        interrupted = activeAttack == WyrmAttack.Breath && cycleTimer <= BreathFireTick;
                        target = p;
                        Start(WyrmAttack.Intercept, target);
                        interceptCooldown = 190;
                        break;
                    }
            }
        }
        Direct(target);
        if (stateTimer == 0)
            for (int i = 0; i < 3; i++)
                Dragon(i).NPC.damage = 0;
        Publish();
        if (++cycleTimer >= Duration())
        {
            cycleTimer = 0;
            recoveryTimer = overloadActive ? Main.rand.Next(10, 13) : Main.rand.Next(16, 23);
            sync = true;
        }
    }

    private static Vector2 RestOffset(int slot) => slot switch
    {
        0 => new Vector2(-395, -180),
        1 => new Vector2(410, 170),
        _ => new Vector2(495, -235)
    };

    private void Publish()
    {
        for (int i = 0; i < 3; i++)
        {
            var d = Dragon(i);
            d.Snapshot(battleState, stateTimer, downMask, casketTimer[i], overloadActive, activeAttack,
                cycleTimer, attackEpoch, lockedAnchorPos);
            d.NPC.netUpdate |= sync || stateTimer % 6 == 0;
            // The normal NPC queue runs before this hook. Deliver interruptions and locks this tick.
            if (sync && Main.netMode == NetmodeID.Server)
            {
                NetMessage.SendData(MessageID.SyncNPC, number: d.NPC.whoAmI);
                d.NPC.netUpdate = false;
            }
        }
        sync = false;
    }

    private void Start(WyrmAttack attack, Player target)
    {
        activeAttack = attack;
        attackEpoch++;
        cycleTimer = 0;
        lockedTargetPlayer = target.whoAmI;
        lockedAnchorPos = target.Center;
        for (int i = 0; i < 3; i++)
            Dragon(i).ResetPose();
        sync = true;
    }

    private WyrmAttack ChooseAttack()
    {
        (WyrmAttack first, WyrmAttack second) = downMask switch
        {
            0 => (WyrmAttack.Hunt, WyrmAttack.Breath),
            4 => (WyrmAttack.Frenzy, WyrmAttack.Scissors),
            1 => (WyrmAttack.Frenzy, WyrmAttack.Ambush),
            2 => (WyrmAttack.Frenzy, WyrmAttack.BloodSeal),
            6 => (WyrmAttack.Inferno, WyrmAttack.CinderCorridor),
            5 => (WyrmAttack.Phantoms, WyrmAttack.Spiral),
            _ => (WyrmAttack.Rift, WyrmAttack.Elegy)
        };
        WyrmAttack last = previous[downMask];
        WyrmAttack next = first;
        if ((seenComboMask & (1 << downMask)) != 0)
        {
            next = last == first ? second : first;
            if (downMask == 0)
            {
                // Hunt : Breath : Triangle = 3 : 3 : 2, with the previous entry removed.
                if (last == WyrmAttack.Triangle)
                    next = Main.rand.NextBool() ? first : second;
                else if (Main.rand.Next(5) < 2)
                    next = WyrmAttack.Triangle;
            }
        }
        seenComboMask |= 1 << downMask;
        return previous[downMask] = next;
    }

    private int Duration() => activeAttack switch
    {
        WyrmAttack.Triangle => 140,
        WyrmAttack.Intercept => 112,
        WyrmAttack.Frenzy => 208,
        WyrmAttack.Scissors => 150,
        WyrmAttack.BloodSeal => 100 + UndyingShockwave.ActiveDuration + 1,
        WyrmAttack.Ambush => 126,
        WyrmAttack.Inferno => 4 * 88,
        WyrmAttack.CinderCorridor => 198,
        WyrmAttack.Phantoms => 3 * 94,
        WyrmAttack.Spiral or WyrmAttack.Elegy => 216,
        WyrmAttack.Rift => 3 * 96,
        WyrmAttack.Reunion => 28 + 52 + 2 * ReunionSpacing + 48 + 6,
        _ => 148
    };

    private void Shot<T>(int slot, Vector2 at, Vector2 velocity, int damage, float a = 0, float b = 0, float c = 0)
        where T : WyrmHazard
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        Projectile.NewProjectile(Dragon(slot).NPC.GetSource_FromAI(), at, velocity, ModContent.ProjectileType<T>(),
            damage, 0, Main.myPlayer, a, b, c);
    }

    private void Beam(int slot, Vector2 origin, Vector2 end, int wait, int duration, float turn = 0) =>
        Shot<UndyingLinkBeam>(slot, origin, end - origin, 30, wait, duration, turn);

    private void Fan(int slot, Vector2 at, Vector2 aim, int count = 5, float gap = .24f)
    {
        Vector2 v = (aim - at).SafeNormalize(Vector2.UnitY) * 14.5f;
        for (int j = 0; j < count; j++)
            Shot<BlightBoneSpear>(slot, at, v.RotatedBy((j - (count - 1) * .5f) * gap), 26);
    }

    private void Runes(int slot, Player p, int flank = 0)
    {
        Vector2 dir = p.velocity.SafeNormalize(new Vector2(p.direction, 0));
        Vector2 predict = p.Center + WyrmArt.Limit(p.velocity * 22, 300);
        Shield(dir, 560, 0);
        if (flank != 0)
            Shield(dir.RotatedBy(flank * MathHelper.ToRadians(38)), 600, 14);

        void Shield(Vector2 heading, float distance, int stagger) =>
            Shot<WeaveRuneSigil>(slot, predict + heading * distance, Vector2.Zero, 28,
                (float)RuneMode.Shield, stagger, (-heading).ToRotation());
    }

    private void Direct(Player p)
    {
        int t = cycleTimer;
        int melee = Down(0) ? 1 : 0;
        int caster = Down(2) ? 1 : 2;
        Player other = activeAttack is WyrmAttack.Hunt or WyrmAttack.Breath or WyrmAttack.Intercept or WyrmAttack.Frenzy
            ? NextPlayer(p.whoAmI) : p;
        bool parked = activeAttack == WyrmAttack.Elegy || activeAttack == WyrmAttack.Frenzy && !Down(0) && !Down(2);
        int side = attackEpoch % 2 == 0 ? -1 : 1;
        for (int i = 0; i < 3; i++)
        {
            var d = Dragon(i);
            bool split = activeAttack == WyrmAttack.Intercept ? i == 0 : i == 1 && !Down(0);
            Player focus = split ? other : p;
            d.NPC.target = focus.whoAmI;
            d.NPC.damage = Down(i) || activeAttack == WyrmAttack.Rift ? 0 : d.NPC.defDamage;
            if (Down(i))
            {
                d.ResetPose();
                int sign = i == 0 || i == 1 && !Down(0) ? -1 : 1;
                if (activeAttack == WyrmAttack.CinderCorridor)
                {
                    if (t < 50)
                        d.Glide(lockedAnchorPos + new Vector2((i == 1 ? -430 : 430), 0), 38);
                    else
                        d.NPC.velocity = Vector2.Zero;
                }
                else if (parked)
                    d.NPC.velocity = Vector2.Zero;
                else
                    d.Glide(p.Center + new Vector2(460 * sign, 220 * (i == 1 ? 1 : -1)));
                continue;
            }
            if (d.NPC.Distance(focus.Center) > 1600 && activeAttack is not (WyrmAttack.Inferno or WyrmAttack.Ambush or WyrmAttack.Rift))
            {
                d.ResetPose();
                d.Glide(focus.Center + new Vector2(i == 0 ? -340 : 420, -210), 52);
                d.NPC.damage = 0;
                continue;
            }
            float wave = MathF.Sin((attackEpoch * 150 + t) * .022f + i);
            Vector2 offset = i switch
            {
                0 => new Vector2(-side * 365, -155 + 120 * wave),
                1 => new Vector2(side * 380, 175 + 95 * wave),
                _ => new Vector2(side * (500 + wave * 60), -205 + wave * 35)
            };
            if ((activeAttack == WyrmAttack.Triangle && t >= 36) || (activeAttack == WyrmAttack.Reunion && t >= 28))
                d.NPC.velocity = Vector2.Zero;
            if (!ControlsMovement(i))
                d.Glide(focus.Center + offset);
        }

        switch (activeAttack)
        {
            case WyrmAttack.Hunt:
            case WyrmAttack.Breath:
            case WyrmAttack.Intercept:
                bool intercept = activeAttack == WyrmAttack.Intercept;
                if (activeAttack == WyrmAttack.Hunt || intercept)
                    Dash(intercept ? 1 : 0, p, t, 24, 32, 33, side);
                if ((!intercept && activeAttack == WyrmAttack.Breath || intercept && interrupted) && t == BreathFireTick)
                {
                    Vector2 from = Dragon(0).NPC.Center;
                    Vector2 aim = (intercept ? other : p).Center - from;
                    for (int i = -1; i <= 1; i++)
                        Shot<CinderBoneRing>(0, from, aim.SafeNormalize(Vector2.UnitY).RotatedBy(i * .42f) * 9, 27);
                }
                if (!intercept && t == 94)
                    Fan(1, Dragon(1).NPC.Center, other.Center + other.velocity * 14);
                if (t is 10 or 44 or 78)
                    Runes(2, p, t == 44 ? side : 0);
                break;
            case WyrmAttack.Triangle:
                if (t == 36)
                    for (int i = 0; i < 3; i++)
                        Beam(i, Dragon(i).NPC.Center, Dragon((i + 1) % 3).NPC.Center, 55, 35);
                break;
            case WyrmAttack.Frenzy:
                int sign = t < 104 ? side : -side;
                Dash(melee, p, t % 104, 22, 34, 36, sign);
                if (caster == 1 && t % 52 == 16)
                    Fan(1, Dragon(1).NPC.Center, other.Center + other.velocity * 20 + new Vector2(sign * 75, 0));
                if (caster == 2)
                {
                    if (melee == 1 && t is 6 or 52 or 98 or 144)
                        Runes(2, p, (t / 46 % 2 == 0 ? 1 : -1) * sign);
                    else if (melee != 1 && t % 104 == 5)
                        for (int i = -1; i <= 1; i += 2)
                        {
                            Vector2 a = p.Center + new Vector2(210 * i, 0);
                            Vector2 span = new Vector2(130 * sign, 460);
                            Beam(2, a - span, a + span, 55, 32);
                        }
                }
                break;
            case WyrmAttack.Scissors:
                Scissors(p, t, side);
                break;
            case WyrmAttack.Ambush:
                Dash(1, p, t, 14, 60, 40, side, portal: true);
                break;
            case WyrmAttack.BloodSeal:
                BloodSeal(t, side);
                break;
            case WyrmAttack.Inferno:
                Dash(0, p, t % 88, 8, 40, 42, t / 88 % 2 == 0 ? side : -side, portal: true);
                if (t % 88 == 72 && portalSucceeded)
                {
                    Vector2 from = Dragon(0).NPC.Center;
                    for (int i = 0; i < 8; i++)
                        Shot<CinderFlameSpike>(0, from, Vector2.UnitX.RotatedBy(MathHelper.PiOver4 * i) * 9, 26);
                    Fan(0, from, p.Center, 3, .38f);
                }
                break;
            case WyrmAttack.CinderCorridor:
                if (t == 50)
                {
                    // Each casket anchors an X. Keep the central 300px lane free even after a long chase.
                    for (int i = 1; i <= 2; i++)
                    {
                        Vector2 at = Dragon(i).NPC.Center;
                        float clearance = Math.Abs(at.X - lockedAnchorPos.X) - 170;
                        if (clearance < 80)
                            continue;
                        for (int direction = -1; direction <= 1; direction += 2)
                        {
                            Vector2 half = new(direction * Math.Min(clearance, 240), 620);
                            Shot<CinderCorridorPillar>(0, at - half, Vector2.Zero, 29, half.X * 2, half.Y * 2);
                        }
                    }
                }
                if (t is 32 or 132)
                {
                    Vector2 from = Dragon(0).NPC.Center;
                    Shot<CinderBoneRing>(0, from, (p.Center - from).SafeNormalize(Vector2.UnitY) * 9, 27);
                }
                break;
            case WyrmAttack.Phantoms:
                Dash(1, p, t % 94, 12, 36, 39, t / 94 % 2 == 0 ? side : -side);
                if (t % 94 == 12)
                    for (int i = -1; i <= 1; i += 2)
                        Shot<BlightPhantom>(1, p.Center + new Vector2(420 * i, -265), Vector2.Zero, 0,
                            p.Center.X + p.velocity.X * 18, p.Center.Y + p.velocity.Y * 18);
                break;
            case WyrmAttack.Spiral:
                Vector2 radial = Vector2.UnitX.RotatedBy(t * .032f * side);
                Dragon(1).Glide(p.Center + radial * 450, 24);
                if (t % 22 == 15)
                    for (int i = 1; i <= 7; i++)
                        Shot<BlightBoneSpear>(1, Dragon(1).NPC.Center, radial.RotatedBy(i * .78f) * 12, 26, side * .012f);
                break;
            case WyrmAttack.Rift:
                var weave = Dragon(2);
                weave.NPC.velocity = Vector2.Zero;
                if (t % 96 == 8 && TryFlank(p, t / 96 == 1 ? -side : side, 320, out Vector2 exit))
                {
                    weave.Teleport(exit);
                    Gate(2, exit, 78);
                    Vector2 axis = (p.Center - exit).SafeNormalize(Vector2.UnitY);
                    for (int i = 0; i < 4; i++)
                        Beam(2, exit, exit + axis.RotatedBy(i * MathHelper.PiOver2) * 1140, 52, 26);
                    sync = true;
                }
                break;
            case WyrmAttack.Elegy:
                for (int i = 0; i < 2; i++)
                {
                    Vector2 from = Dragon(i).NPC.Center;
                    if (t == 0)
                    {
                        Vector2 aim = (lockedAnchorPos - from).SafeNormalize(Vector2.UnitY).RotatedBy(-.65f * side);
                        Beam(2, from, from + aim * 1340, 60, 145, side * MathHelper.PiOver4 / 60);
                    }
                    if (t % 56 == 26 + 18 * i)
                    {
                        Vector2 v = (p.Center - from).SafeNormalize(Vector2.UnitY);
                        if (i == 0)
                            Shot<CinderBoneRing>(0, from, v * 11, 26);
                        else
                            Fan(1, from, p.Center, 3, .34f);
                    }
                }
                break;
            case WyrmAttack.Reunion:
                if (t == 28)
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 from = Dragon(i).NPC.Center;
                        Vector2 aim = (lockedAnchorPos - from).SafeNormalize(Vector2.UnitY).RotatedBy(-.45f * side);
                        Beam(i, from, from + aim * 1300, 52 + i * ReunionSpacing, 48, side * .019f);
                    }
                break;
        }
    }

    private bool ControlsMovement(int i) => activeAttack switch
    {
        WyrmAttack.Triangle => cycleTimer >= 36,
        WyrmAttack.Reunion => cycleTimer >= 28,
        WyrmAttack.Scissors => true,
        WyrmAttack.Hunt or WyrmAttack.Inferno or WyrmAttack.BloodSeal => i == 0,
        WyrmAttack.Intercept or WyrmAttack.Phantoms or WyrmAttack.Ambush or WyrmAttack.Spiral => i == 1,
        WyrmAttack.Frenzy => i == (Down(0) ? 1 : 0),
        WyrmAttack.Rift => i == 2,
        _ => false
    };

    private bool SafePoint(Vector2 point, float distance)
    {
        if (!WorldGen.InWorld((int)(point.X / 16), (int)(point.Y / 16), 12))
            return false;
        foreach (Player player in Main.ActivePlayers)
            if (InBattle(player) && player.WithinRange(point, distance))
                return false;
        foreach (Projectile proj in Main.ActiveProjectiles)
            if (proj.ModProjectile is UndyingLinkBeam beam && beam.Near(point, 64) ||
                proj.ModProjectile is CinderCorridorPillar pillar && pillar.Near(point, 64))
                return false;
        return true;
    }

    private bool TryFlank(Player p, int side, float distance, out Vector2 at)
    {
        for (int i = 0; i < 12; i++)
        {
            float x = side * (i < 6 ? 1 : -1) * (415 + i % 3 * 105);
            float y = (i % 6 < 3 ? -1 : 1) * (160 + i % 3 * 65);
            at = p.Center + new Vector2(x, y);
            if (SafePoint(at, distance))
                return true;
        }
        at = default;
        return false;
    }

    private void Dash(int slot, Player p, int tick, int prep, int warn, float speed, int side, bool portal = false)
    {
        var d = Dragon(slot);
        NPC n = d.NPC;
        int age = tick - prep - warn;
        if (portal && tick == 0)
            portalSucceeded = false;
        if (portal && (age < 0 || !portalSucceeded))
            n.damage = 0;
        if (n.Distance(p.Center) > 1600 && !portal)
            return;
        // A dragon returning from outside the arena must not resume a missed windup with old endpoints.
        if (tick > prep && age <= 0 && !d.Aiming)
        {
            n.damage = 0;
            d.Glide(p.Center + new Vector2(-side * 395, -235), 28);
            return;
        }
        if (tick < prep)
        {
            d.ResetPose();
            d.Glide(p.Center + new Vector2(-side * 395, -235), 28);
            return;
        }
        if (age < 0)
        {
            n.velocity = Vector2.Zero;
            if (tick == prep)
            {
                d.AuxiliaryPos = n.Center;
                if (portal)
                {
                    if (!TryFlank(p, side, 340, out d.AuxiliaryPos))
                        return;
                    Gate(slot, n.Center, warn);
                    Gate(slot, d.AuxiliaryPos, warn);
                }
            }
            if (age <= -24)
            {
                Vector2 lead = WyrmArt.Limit(p.velocity * (24 + Vector2.Distance(d.AuxiliaryPos, p.Center) / speed), 480);
                d.LockedPos = d.AuxiliaryPos + (p.Center + lead - d.AuxiliaryPos).SafeNormalize(Vector2.UnitY) * (speed * 24);
            }
            d.Aiming = true;
            d.Locked = age >= -24;
            sync |= tick == prep || age == -24;
            return;
        }
        if (age == 0 && d.Aiming)
        {
            if (portal)
            {
                // Never silently redirect a locked charge when another player approaches the gate.
                if (!SafePoint(d.AuxiliaryPos, 340))
                {
                    d.ResetPose();
                    sync = true;
                    return;
                }
                portalSucceeded = true;
                d.Teleport(d.AuxiliaryPos);
                n.damage = n.defDamage;
            }
            n.velocity = (d.LockedPos - d.AuxiliaryPos) / 24;
            d.Aiming = d.Locked = false;
            d.Charging = true;
            sync = true;
        }
        if (age < 24 && d.Charging)
        {
            if (slot == 0)
                n.damage = (int)(n.defDamage * 1.15f);
            if (age % 6 == 0 && slot != 2)
            {
                if (slot == 1 && DirectorPhase == 2)
                    Shot<BlightBoneSpear>(slot, n.Center, n.velocity.RotatedBy(side * MathHelper.PiOver2) * .22f, 24);
                else if (slot == 0 || DirectorPhase == 1)
                    Shot<CinderFlameSpike>(slot, n.Center, Vector2.Zero, 25, 32);
            }
        }
        else
        {
            sync |= d.Charging;
            d.ResetPose();
            n.velocity *= .72f;
        }
    }

    private void Gate(int slot, Vector2 at, int wait) =>
        Shot<WeaveRuneSigil>(slot, at, Vector2.Zero, 0, (float)RuneMode.Gate, wait);

    private void Scissors(Player p, int t, int side)
    {
        var cinder = Dragon(0);
        var blight = Dragon(1);
        Vector2 pivot = lockedAnchorPos + new Vector2(380 * side, 0);
        Vector2 arm = new Vector2(-740 * side, 0).RotatedBy(-1.1f * side);
        if (t < 34)
        {
            cinder.Glide(pivot + arm, 36);
            blight.Glide(pivot, 32);
            return;
        }
        if (t == 34)
        {
            lockedAnchorPos = blight.NPC.Center;
            cinder.AuxiliaryPos = cinder.NPC.Center - lockedAnchorPos;
            Beam(0, lockedAnchorPos, cinder.NPC.Center, 52, 60, side * .037f);
            sync = true;
        }
        blight.NPC.velocity = Vector2.Zero;
        if (t == 72 || t == 114)
            Fan(1, blight.NPC.Center, p.Center);
        float angle = Math.Clamp(t - 86, 0, 60) * side * .037f;
        cinder.NPC.velocity = lockedAnchorPos + cinder.AuxiliaryPos.RotatedBy(angle) - cinder.NPC.Center;
        cinder.Charging = t is >= 86 and < 146;
        sync |= t is 86 or 146;
    }

    private void BloodSeal(int t, int side)
    {
        var d = Dragon(0);
        if (t == 0)
        {
            sealValid = false;
            for (int i = 0; i < 8; i++)
            {
                Vector2 center = lockedAnchorPos + new Vector2((i % 2 == 0 ? side : -side) * (360 + i / 2 * 65), i / 2 * 60);
                if (!SafePoint(center, 340))
                    continue;
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector2 gap = center + Vector2.UnitX * (sign * WeaveRuneSigil.SealRadius);
                    if (!SafePoint(gap, 340))
                        continue;
                    lockedAnchorPos = center;
                    sealExit = sign;
                    sealValid = true;
                    Shot<WeaveRuneSigil>(2, center, Vector2.Zero, 28, (float)RuneMode.Seal, 100, sign);
                    break;
                }
                if (sealValid)
                    break;
            }
        }
        if (!sealValid)
        {
            d.NPC.damage = 0;
            d.NPC.velocity *= .8f;
            return;
        }
        if (t < 46)
            d.Glide(lockedAnchorPos - new Vector2(0, 500), 35);
        else if (t < 86)
        {
            d.NPC.velocity = Vector2.Zero;
            d.Aiming = d.Locked = true;
            d.AuxiliaryPos = d.NPC.Center;
            d.LockedPos = lockedAnchorPos;
            sync |= t == 46;
            if (t == 70)
                foreach (Projectile proj in Main.ActiveProjectiles)
                    if (proj.ModProjectile is CinderFlameSpike && (proj.Center.X - lockedAnchorPos.X) * sealExit > 0)
                        proj.Kill();
        }
        else if (t < 100)
        {
            d.Aiming = d.Locked = false;
            d.Charging = true;
            d.NPC.velocity = (lockedAnchorPos - d.AuxiliaryPos) / 14;
            sync |= t == 86;
        }
        else
        {
            d.ResetPose();
            d.NPC.velocity = Vector2.Zero;
            if (t == 100)
            {
                sync = true;
                Shot<UndyingShockwave>(0, lockedAnchorPos, Vector2.Zero, 32, 0, 0, sealExit);
            }
        }
    }
}
