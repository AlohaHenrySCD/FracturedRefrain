using System;
using System.Collections.Generic;
using System.IO;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.UI;
using FracturedRefrain.Common.VFX;
using FracturedRefrain.Content.Items.Consumables;
using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public abstract class UndyingWyrmBase : ModNPC
{
    internal abstract int Slot { get; }
    internal int BattleId;
    internal bool SuppressLoot, Aiming, Locked, Charging;
    internal Vector2 LockedPos, AuxiliaryPos;
    internal int DownMask { get; private set; }
    internal int CasketTimer { get; private set; }
    internal int ShieldHp { get; private set; }
    internal int WardBrokenTimer { get; private set; }
    internal bool OverloadActive { get; private set; }
    internal WyrmBattleState BattleState { get; private set; }
    internal bool Down => (DownMask & (1 << Slot)) != 0;
    internal bool Armored => Slot != 2 && DownMask == 0 && WardBrokenTimer == 0;
    internal const int MaxWard = 8500;
    private int shieldTime, stateTimer, attackEpoch, attackTimer, warpId;
    private WyrmAttack attack;
    private Vector2 lockedAnchorPos;
    private float wingPhase, headAngle;
    private int shake, wingTick, nextBeat, oldFrameCount;
    private readonly Vector2[] tail = new Vector2[8];
    private readonly int[] oldFrame = new int[6];
    private bool receivedState;
    private int cueEpoch = -1, lastStateCue;
    private bool wasLocked, wasCharging;
    private const int WardDuration = 480;
    private const string Victory = "Mods.FracturedRefrain.Common.UndyingWyrms.Victory";

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 4;
        NPCID.Sets.TrailCacheLength[Type] = 6;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 88;
        NPC.height = 72;
        (NPC.lifeMax, NPC.damage, NPC.defense) = Slot switch
        {
            0 => (58000, 56, 38),
            1 => (54000, 54, 34),
            _ => (48000, 48, 28)
        };
        NPC.BossBar = Slot == 0 ? ModContent.GetInstance<UndyingWyrmsBossBar>() : ModContent.GetInstance<HiddenWyrmBossBar>();
        NPC.value = Item.buyPrice(gold: 25);
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.dontTakeDamage = true;
        NPC.HitSound = SoundID.NPCHit2;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)(NPC.lifeMax * .72f * balance * bossAdjustment);

    public override bool CheckActive() => false;
    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => Down ? false : null;

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (BattleId == 0)
                UndyingWyrmsWorldSystem.Current.Awaken(this);
            if (!NPC.active)
                return;
        }
        else if (receivedState)
        {
            if (CasketTimer > 0)
                CasketTimer--;
            stateTimer++;
            attackTimer++;
        }

        if (shieldTime > 0)
            ShieldHp = Math.Min(ShieldHp, MaxWard * --shieldTime / WardDuration);
        if (WardBrokenTimer > 0 && --WardBrokenTimer == 0 && Main.netMode != NetmodeID.MultiplayerClient)
            NPC.netUpdate = true;
        if (Main.netMode != NetmodeID.Server)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient && receivedState)
                PlayCues();
            Animate();
        }
    }

    internal void Teleport(Vector2 point)
    {
        NPC.Center = point;
        NPC.velocity = Vector2.Zero;
        NPC.netUpdate = true;
        warpId++;
        if (Main.netMode != NetmodeID.Server)
            ResetHistory();
    }

    private void ResetHistory()
    {
        NPC.netOffset = Vector2.Zero;
        Array.Fill(NPC.oldPos, NPC.position);
        Array.Clear(NPC.oldRot);
        Array.Clear(oldFrame);
        Array.Fill(tail, NPC.Center);
        oldFrameCount = 0;
    }

    internal void ResetPose() => Aiming = Locked = Charging = false;

    internal void Glide(Vector2 to, float maxSpeed = 24)
    {
        Vector2 delta = to - NPC.Center;
        if (delta.LengthSquared() > 1250 * 1250)
        {
            maxSpeed = 52;
            NPC.damage = 0;
        }
        NPC.velocity = Vector2.Lerp(NPC.velocity, WyrmArt.Limit(delta * .095f, maxSpeed), .21f);
    }

    internal void ClearWard() => ShieldHp = shieldTime = WardBrokenTimer = 0;

    internal void BreakWard()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || NPC.dontTakeDamage || Slot == 2 || DownMask != 0)
            return;
        ClearWard();
        WardBrokenTimer = 180;
        NPC.netUpdate = true;
        if (Main.netMode != NetmodeID.Server)
            BreakFx();
    }

    private void BreakFx()
    {
        SoundEngine.PlaySound(SoundID.Shatter with { Pitch = .45f }, NPC.Center);
        WyrmArt.Burst(NPC.Center, Color.Lavender, 36);
    }

    internal void RefreshWard()
    {
        if (Slot == 2 || DownMask != 0 || WardBrokenTimer > 0 || NPC.dontTakeDamage || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        ShieldHp = MaxWard;
        shieldTime = WardDuration;
        NPC.netUpdate = true;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        modifiers.FinalDamage *= DownMask switch
        {
            0 => Armored ? .68f : 1f,
            1 or 2 or 4 => OverloadActive ? 1.40f : 1.25f,
            _ => OverloadActive ? 1.55f : 1.40f
        };
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode != NetmodeID.Server)
            shake = 5;
        // Network strikes contain finalized damage. HitEffect runs after subtraction, before checkDead.
        if (ShieldHp > 0 && !hit.InstantKill && !NPC.dontTakeDamage)
        {
            int absorbed = Math.Min(hit.Damage, ShieldHp);
            NPC.life = Math.Min(NPC.lifeMax, NPC.life + absorbed);
            ShieldHp -= absorbed;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                NPC.netUpdate = true;
        }
    }

    public override bool CheckDead()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && BattleState == WyrmBattleState.FinalCollapse && Slot == 0)
            return true;
        var world = UndyingWyrmsWorldSystem.Current;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (world.IsFinisher(this))
                return true;
            world.RegisterPendingDown(this);
            NPC.netUpdate = true;
        }
        NPC.life = 1;
        NPC.damage = 0;
        NPC.dontTakeDamage = true;
        return false;
    }

    public override bool PreKill() => UndyingWyrmsWorldSystem.Current.IsFinisher(this);
    public override void OnKill() => UndyingWyrmsWorldSystem.RecordKill();
    public override void BossLoot(ref int potionType) => potionType = ItemID.SuperHealingPotion;

    public override bool ModifyDeathMessage(ref NetworkText customText, ref Color color)
    {
        if (Language.Exists(Victory))
            customText = NetworkText.FromKey(Victory);
        return true;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        if (Slot != 0)
            return;
        npcLoot.Add(ItemDropRule.BossBag(ModContent.ItemType<UndyingWyrmsBag>()));
        var classic = new LeadingConditionRule(new Conditions.NotExpert());
        foreach (var reward in UndyingWyrmsBag.Rewards())
            classic.OnSuccess(reward);
        npcLoot.Add(classic);
    }

    internal void Snapshot(WyrmBattleState state, int elapsed, int mask, int time, bool overload,
        WyrmAttack id, int timer, int epoch, Vector2 anchor)
    {
        bool wasDown = Down;
        BattleState = state;
        stateTimer = elapsed;
        DownMask = mask;
        CasketTimer = time;
        OverloadActive = overload;
        attack = id;
        attackTimer = timer;
        attackEpoch = epoch;
        lockedAnchorPos = anchor;
        NPC.dontTakeDamage = Down || state == WyrmBattleState.IntroRitual;
        if (Down)
            NPC.life = 1;
        if (Main.netMode != NetmodeID.Server)
            Observe(wasDown);
    }

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write(BattleId);
        w.Write(UndyingWyrmsWorldSystem.Current.MinimumEpoch);
        w.Write((byte)BattleState);
        w.Write(stateTimer);
        w.Write((byte)DownMask);
        w.Write((ushort)Math.Clamp(CasketTimer, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(ShieldHp, 0, ushort.MaxValue));
        w.Write((ushort)Math.Clamp(shieldTime, 0, ushort.MaxValue));
        w.Write((byte)WardBrokenTimer);
        w.Write(OverloadActive);
        w.Write((byte)attack);
        w.Write((ushort)Math.Clamp(attackTimer, 0, ushort.MaxValue));
        w.Write(attackEpoch);
        w.WriteVector2(lockedAnchorPos);
        w.WriteVector2(LockedPos);
        w.WriteVector2(AuxiliaryPos);
        w.Write(warpId);
        w.Write(Aiming);
        w.Write(Locked);
        w.Write(Charging);
        w.Write(NPC.damage);
        w.Write(NPC.dontTakeDamage);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        bool wasDown = Down, intact = WardBrokenTimer == 0;
        int previousWarp = warpId;
        BattleId = r.ReadInt32();
        UndyingWyrmsWorldSystem.Current.ObserveEpoch(BattleId, r.ReadInt32());
        BattleState = (WyrmBattleState)r.ReadByte();
        stateTimer = r.ReadInt32();
        DownMask = r.ReadByte();
        CasketTimer = r.ReadUInt16();
        ShieldHp = r.ReadUInt16();
        shieldTime = r.ReadUInt16();
        WardBrokenTimer = r.ReadByte();
        OverloadActive = r.ReadBoolean();
        attack = (WyrmAttack)r.ReadByte();
        attackTimer = r.ReadUInt16();
        attackEpoch = r.ReadInt32();
        lockedAnchorPos = r.ReadVector2();
        LockedPos = r.ReadVector2();
        AuxiliaryPos = r.ReadVector2();
        warpId = r.ReadInt32();
        Aiming = r.ReadBoolean();
        Locked = r.ReadBoolean();
        Charging = r.ReadBoolean();
        NPC.damage = r.ReadInt32();
        NPC.dontTakeDamage = r.ReadBoolean();
        if (Main.netMode != NetmodeID.Server && BattleId != 0 && NPC.active)
        {
            if (!receivedState || previousWarp != warpId)
                ResetHistory();
            if (receivedState && intact && WardBrokenTimer > 0)
                BreakFx();
            Observe(wasDown);
        }
    }

    private void Observe(bool wasDown)
    {
        if (!receivedState)
        {
            // A first snapshot may arrive half way through any act. Consume its entire history.
            receivedState = true;
            cueEpoch = attackEpoch;
            lastStateCue = stateTimer;
            wasLocked = Locked;
            wasCharging = Charging;
            return;
        }
        if (wasDown != Down)
        {
            ResetHistory();
            SoundEngine.PlaySound(Down ? SoundID.Shatter : SoundID.Roar with { Pitch = .12f * Slot }, NPC.Center);
            WyrmArt.Burst(NPC.Center, WyrmArt.Soul(Slot), 32);
            WyrmArt.Punch(NPC.Center, Down ? "Casket" : "Break", 4);
        }
        PlayCues();
    }

    private void PlayCues()
    {
        if (attackEpoch != cueEpoch)
        {
            cueEpoch = attackEpoch;
            lastStateCue = -1;
            wasLocked = wasCharging = false;
            if (BattleState == WyrmBattleState.CasketTransition)
            {
                shake = 6;
                if (Slot == 0)
                    SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -.75f }, NPC.Center);
            }
        }
        bool Crossed(int frame) => lastStateCue < frame && stateTimer >= frame;
        if (BattleState == WyrmBattleState.IntroRitual)
        {
            if (Crossed(40 + Slot * 20))
            {
                SoundEngine.PlaySound(SoundID.NPCHit2 with { Pitch = -.45f + .2f * Slot }, NPC.Center);
                WyrmArt.Burst(NPC.Center, WyrmArt.Soul(Slot), 26);
            }
            if (Crossed(95))
            {
                SoundEngine.PlaySound(SoundID.Roar with { Pitch = -.3f + .28f * Slot, MaxInstances = 3 }, NPC.Center);
                if (Slot == 0)
                    WyrmArt.Punch(NPC.Center, "Ritual", 3);
            }
        }
        else if (BattleState == WyrmBattleState.FinalCollapse && Slot == 0 &&
            (Crossed(18) || Crossed(36) || Crossed(54) || Crossed(66) || Crossed(82) || Crossed(89)))
        {
            float f = stateTimer / 90f;
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = .4f - f, MaxInstances = 4 }, NPC.Center);
            WyrmArt.Punch(NPC.Center, "Collapse", 2 + 7 * f);
            WyrmArt.Burst(NPC.Center, Color.White, 38);
        }
        else if (BattleState == WyrmBattleState.Combat && !Down)
        {
            if (Locked && !wasLocked)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = .23f * Slot }, AuxiliaryPos);
            if (Charging && !wasCharging)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -.28f + .19f * Slot }, NPC.Center);
                WyrmArt.Punch(NPC.Center, "Charge", 3);
            }
        }
        wasLocked = Locked;
        wasCharging = Charging;
        lastStateCue = Math.Max(lastStateCue, stateTimer);
    }

    private int HeadFrame => Charging ? 3 :
        BattleState == WyrmBattleState.CasketTransition ||
        BattleState == WyrmBattleState.IntroRitual && stateTimer >= 95 ||
        attack == WyrmAttack.Breath && Slot == 0 && attackTimer is >= 35 and < 55 ||
        attack == WyrmAttack.Rift && Slot == 2 && attackTimer % 96 is >= 56 and < 86
        ? 2 : Aiming ? 1 : 0;

    private bool Solo => DownMask is 3 or 5 or 6;

    private void Animate()
    {
        if (shake > 0)
            shake--;
        wingPhase = (wingPhase + (Charging ? .06f : .115f)) % MathHelper.TwoPi;
        wingTick++;
        for (int i = oldFrame.Length - 1; i > 0; i--)
        {
            NPC.oldPos[i] = NPC.oldPos[i - 1];
            NPC.oldRot[i] = NPC.oldRot[i - 1];
            oldFrame[i] = oldFrame[i - 1];
        }
        NPC.oldPos[0] = NPC.position;
        NPC.oldRot[0] = headAngle;
        oldFrame[0] = HeadFrame;
        oldFrameCount = Math.Min(oldFrame.Length, oldFrameCount + 1);

        Vector2 face = Charging ? NPC.velocity : Aiming ? LockedPos - AuxiliaryPos :
            NPC.HasValidTarget ? Main.player[NPC.target].Center - NPC.Center : Vector2.UnitX;
        headAngle = headAngle.AngleTowards(face.ToRotation(), Charging ? .38f : .13f);
        Vector2 joint = NPC.Center - new Vector2(MathF.Cos(headAngle) < 0 ? -42 : 42, 0);
        for (int i = 0; i < tail.Length; i++)
        {
            Vector2 drift = -headAngle.ToRotationVector2().RotatedBy(.3f * MathF.Sin(wingPhase - i * .6f));
            Vector2 link = tail[i] - joint;
            if (link.LengthSquared() > 180 * 180 || oldFrameCount <= 1)
                link = drift;
            Vector2 direction = Vector2.Lerp(link.SafeNormalize(drift), drift, .24f).SafeNormalize(drift);
            tail[i] = joint += direction * (i < 3 ? 27 : i < 6 ? 21 : 15);
        }
        Lighting.AddLight(NPC.Center, WyrmArt.Soul(Slot).ToVector3() * (Down ? .5f : .85f));
        if (Slot == 0 && OverloadActive && --nextBeat <= 0)
        {
            int time = Remaining();
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = .32f, Pitch = -.95f }, NPC.Center);
            nextBeat = 12 + time / 12;
        }
        if (!OverloadActive)
            nextBeat = 0;
    }

    internal int Remaining()
    {
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is UndyingWyrmBase d && d.BattleId == BattleId && d.Down)
                return d.CasketTimer;
        return 0;
    }

    private void DrawLinks(SpriteBatch batch)
    {
        UndyingWyrmBase b = null, c = null;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is UndyingWyrmBase d && d.BattleId == BattleId)
            {
                if (d.Slot == 1) b = d;
                if (d.Slot == 2) c = d;
            }
        if (b == null || c == null)
            return;
        Link(this, b);
        Link(b, c);
        Link(c, this);

        void Link(UndyingWyrmBase from, UndyingWyrmBase to)
        {
            Vector2 a = from.NPC.Center, z = to.NPC.Center;
            Color color = WyrmArt.Soul(to.Slot);
            if (BattleState == WyrmBattleState.IntroRitual && stateTimer < 95)
            {
                if (stateTimer < 40)
                {
                    WyrmArt.Dashes(batch, a, Vector2.Lerp(a, z, stateTimer / 40f), color, 3);
                    WyrmStripDrawer.DrawBeam(z - Vector2.UnitY * 750, z, color * .6f, 10, stateTimer / 40f, false);
                }
                return;
            }
            if (from.Down && to.Down && BattleState != WyrmBattleState.FinalCollapse)
                return;
            float speed = OverloadActive ? 2.4f : .8f;
            float phase = Main.GlobalTimeWrappedHourly * speed;
            if (OverloadActive)
                color = Color.Lerp(color, Color.White, .5f + .5f * MathF.Sin(phase * 7));
            WyrmArt.Line(batch, a, z, color * (to.Down ? .42f : .22f), 2);
            Span<Vector2> chain = stackalloc Vector2[2] { a, z };
            WyrmStripDrawer.DrawRibbon(chain, color * .5f, 9);
            for (int i = 0; i < 5; i++)
                WyrmArt.Light("SoulStar", Vector2.Lerp(a, z, (phase * .4f + i * .2f) % 1), color, phase, .22f);
        }
    }

    private void DrawCasket(SpriteBatch batch, Color soul, Color bone)
    {
        if (BattleState == WyrmBattleState.FinalCollapse)
        {
            float f = MathHelper.Clamp(stateTimer / 66f, 0, 1);
            Vector2 at = NPC.Center + (wingPhase * 2 + Slot * MathHelper.TwoPi / 3).ToRotationVector2() * (1 - f) * 96;
            WyrmArt.Light("SoftGlow", at, soul, wingPhase, 2 + f);
            WyrmArt.Light("SoulStar", at, Color.White, -wingPhase, 1 + f);
            if (Slot == 0 && stateTimer >= 66)
            {
                float burst = MathHelper.Clamp((stateTimer - 66) / 24f, 0, 1);
                WyrmArt.Light("FlareRing", lockedAnchorPos, Color.White * (1 - burst), wingPhase, .5f + burst * 11);
                WyrmArt.Light("SoulStar", lockedAnchorPos, Color.White, wingPhase, 2 + 6 * MathF.Sin(burst * MathHelper.Pi));
            }
            return;
        }
        float charge = 1 - CasketTimer / (float)UndyingWyrmsWorldSystem.CasketDuration;
        float pulse = MathF.Sin(Main.GlobalTimeWrappedHourly * (OverloadActive ? 18 : 6));
        int frame = OverloadActive ? 2 : charge > .5f ? 1 : 0;
        Color hot = Color.Lerp(soul, Color.White, OverloadActive ? .5f + pulse * .5f : .2f);
        float jitter = CasketTimer <= 40 ? 7 : OverloadActive ? 1.6f : 0;
        Vector2 center = NPC.Center + (wingPhase * 24).ToRotationVector2() * (jitter + shake);
        WyrmArt.Frame(batch, "WyrmCasket", center, bone, 0, false, 3, frame, new Vector2(56));
        WyrmArt.Frame(batch, "WyrmCasket_Glow", center, hot, 0, false, 3, frame, new Vector2(56));
        WyrmArt.Light("SoulStar", center, hot, -wingPhase, .45f + charge * .45f + pulse * .1f);
        WyrmArt.Arc(batch, center, 59, Color.Black * .6f, 7);
        WyrmArt.Arc(batch, center, 59, hot, 4, -MathHelper.PiOver2, charge * MathHelper.TwoPi);
        if (CasketTimer <= 40)
            WyrmArt.Light("FlareRing", center, hot, wingPhase, .66f + CasketTimer * .02f);
    }

    private static void Neck(SpriteBatch batch, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        // Build a local arc-length table so the five joints keep even spacing on tight bends.
        Span<Vector2> curve = stackalloc Vector2[25];
        Span<float> length = stackalloc float[25];
        curve[0] = a;
        length[0] = 0;
        for (int i = 1; i <= 24; i++)
        {
            float t = i / 24f, u = 1 - t;
            curve[i] = a * (u * u * u) + b * (3 * t * u * u) + c * (3 * t * t * u) + d * (t * t * t);
            length[i] = length[i - 1] + Vector2.Distance(curve[i - 1], curve[i]);
        }
        int j = 1;
        for (int i = 0; i < 5; i++)
        {
            float target = (i + .5f) * length[24] / 5;
            while (j < 24 && length[j] < target)
                j++;
            float f = (target - length[j - 1]) / Math.Max(.001f, length[j] - length[j - 1]);
            Vector2 at = Vector2.Lerp(curve[j - 1], curve[j], f);
            WyrmArt.Frame(batch, "WyrmNeckVertebra", at, color, (curve[j] - curve[j - 1]).ToRotation(),
                false, 3, i % 3, new Vector2(18, 16));
        }
    }

    private string wing, wingGlow, front, frontGlow, back, claw, blade, bladeGlow, headGlow;
    private void CacheNames()
    {
        if (wing != null)
            return;
        wing = Name + "Wing";
        wingGlow = wing + "_Glow";
        front = Name + "RibcageFront";
        frontGlow = front + "_Glow";
        back = Name + "RibcageBack";
        claw = Name + "Claw";
        blade = Name + "Tail";
        bladeGlow = blade + "_Glow";
        headGlow = Name + "_Glow";
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || BattleId == 0)
            return false;
        CacheNames();
        if (Slot == 0)
            DrawLinks(batch);
        Vector2 center = NPC.Center;
        Color soul = WyrmArt.Soul(Slot);
        Color bone = Color.Lerp(drawColor, Color.White, .3f);
        if (Down)
        {
            DrawCasket(batch, soul, bone);
            return false;
        }
        if (BattleState == WyrmBattleState.IntroRitual && stateTimer < 40 + Slot * 20)
        {
            WyrmArt.Light("FlareRing", center, soul, wingPhase, 1.2f);
            WyrmArt.Light("SoulStar", center, soul, -wingPhase, .6f + stateTimer / 80f);
            return false;
        }
        if (Aiming)
        {
            Color aim = Color.Lerp(soul, Color.White, Locked ? .7f : .25f);
            WyrmArt.Dashes(batch, AuxiliaryPos, LockedPos, aim, 3);
            Vector2 edge = (LockedPos - AuxiliaryPos).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * 36;
            for (int i = -1; i <= 1; i += 2)
                WyrmArt.Line(batch, AuxiliaryPos + edge * i, LockedPos + edge * i, aim * .65f, 2);
        }
        bool flip = MathF.Cos(headAngle) < 0;
        float sign = flip ? -1 : 1;
        float tilt = MathHelper.Clamp(NPC.velocity.Y * .014f, -.36f, .36f) * sign;
        float wave = MathF.Sin(wingPhase);
        int flap = wingTick / (DownMask == 0 ? 6 : 4) % 5;
        int chest = DownMask != 0 || WardBrokenTimer > 0 ? 1 : 0;
        Vector2 headPivot = new(28, 56);
        Vector2 shoulder = center + new Vector2(9 * sign, -23);
        Vector2 root = center + new Vector2(36 * sign, -12);
        Vector2 forward = headAngle.ToRotationVector2();
        Vector2 jaw = root + forward * 79 + new Vector2(sign * 14, -8 + 5 * wave);

        // 1. Afterimages and charge trail.
        if ((Charging || Solo) && oldFrameCount > 0)
        {
            Span<Vector2> trail = stackalloc Vector2[7];
            trail[0] = center;
            for (int i = oldFrameCount - 1; i >= 0; i--)
            {
                float angle = NPC.oldRot[i];
                bool left = MathF.Cos(angle) < 0;
                Vector2 pos = trail[i + 1] = NPC.oldPos[i] + NPC.Size * .5f;
                Vector2 pastJaw = pos + new Vector2(left ? -50 : 50, -20) + angle.ToRotationVector2() * 79;
                WyrmArt.Frame(batch, Name, pastJaw, soul * ((6 - i) * .045f), angle + (left ? MathHelper.Pi : 0),
                    left, 4, oldFrame[i], headPivot);
            }
            if (Charging)
                WyrmStripDrawer.DrawRibbon(trail[..(oldFrameCount + 1)], soul, 56);
        }

        // 2. Far wing. The authored wing extends right, away from a left-facing head.
        void Wing(Vector2 at, int frame, Color color, float intensity)
        {
            Vector2 pivot = new(36, 118);
            WyrmArt.Frame(batch, wing, at, color, tilt, !flip, 6, frame, pivot);
            WyrmArt.Frame(batch, wingGlow, at, Color.White * intensity, tilt, !flip, 6, frame, pivot);
        }
        Wing(shoulder, Charging ? 5 : (flap + 1) % 5, new Color(bone.ToVector3() * new Color(155, 150, 175).ToVector3()), .55f);

        // 3. Graduated tail and terminal blade.
        Vector2 prev = center - new Vector2(42 * sign, 0);
        for (int i = 0; i < tail.Length; i++)
        {
            string vertebra = i < 3 ? "WyrmTailVertebraLarge" : i < 6 ? "WyrmTailVertebraMid" : "WyrmTailVertebraSmall";
            WyrmArt.Frame(batch, vertebra, (prev + tail[i]) * .5f, bone, (prev - tail[i]).ToRotation(),
                false, 1, 0, i < 3 ? new Vector2(18, 16) : i < 6 ? new Vector2(14, 12) : new Vector2(10, 9));
            prev = tail[i];
        }
        float tip = (tail[^2] - tail[^1]).ToRotation();
        WyrmArt.Frame(batch, blade, prev, bone, tip, false, 1, 0, new Vector2(74, 22));
        WyrmArt.Frame(batch, bladeGlow, prev, Color.White, tip, false, 1, 0, new Vector2(74, 22));

        // 4–7. The opaque front ribs mask the core and the base of the neck.
        Vector2 ribPivot = new(68, 54);
        WyrmArt.Frame(batch, back, center, bone, tilt, flip, 2, chest, ribPivot);
        float core = (OverloadActive ? 1.28f : chest == 1 ? 1 : .72f) + .08f * wave;
        WyrmArt.Light("SoftGlow", center, soul, 0, core * 1.8f);
        WyrmArt.Light("SoulStar", center, soul, wingPhase, core);
        WyrmArt.Light("SoulStar", center, Color.White, -wingPhase, core * .55f);
        Neck(batch, root, root + new Vector2(sign * 48, -47), jaw - forward * 45, jaw, bone);
        WyrmArt.Frame(batch, front, center, bone, tilt, flip, 2, chest, ribPivot);
        WyrmArt.Frame(batch, frontGlow, center, Color.White, tilt, flip, 2, chest, ribPivot);
        WyrmArt.Frame(batch, claw, center + new Vector2(sign * 28, 23), bone, tilt, flip, 2, Charging ? 1 : 0, new Vector2(16, 12));

        // 8–10. Jaw shake is local to the art. No collision coordinates are changed.
        jaw += (wingPhase * 32).ToRotationVector2() * shake;
        float rotation = headAngle + (flip ? MathHelper.Pi : 0);
        WyrmArt.Frame(batch, Name, jaw, bone, rotation, flip, 4, HeadFrame, headPivot);
        WyrmArt.Frame(batch, headGlow, jaw, Color.White, rotation, flip, 4, HeadFrame, headPivot);
        Wing(shoulder - new Vector2(sign * 27, -5), Charging ? 5 : flap, bone, 1);
        if (ShieldHp > 0)
            WyrmArt.Arc(batch, center, 75 + wave * 3, Color.Lavender * .9f, 4, wingPhase, MathHelper.TwoPi * ShieldHp / MaxWard);
        if (WardBrokenTimer > 0)
            for (int i = 0; i < 6; i++)
                WyrmArt.Light("SoulStar", center + (wingPhase + i * MathHelper.TwoPi / 6).ToRotationVector2() * 72,
                    Color.Lavender, -wingPhase, .25f * Math.Min(1, WardBrokenTimer / 30f));
        return false;
    }
}

internal static class WyrmArt
{
    private const string Path = "FracturedRefrain/Content/NPCs/Bosses/UndyingWyrms/";
    internal static Color Soul(int i) => i switch
    {
        0 => new Color(255, 68, 55),
        1 => new Color(93, 255, 132),
        _ => new Color(201, 114, 255)
    };

    internal static Vector2 Limit(Vector2 v, float max) =>
        v.LengthSquared() > max * max ? Vector2.Normalize(v) * max : v;

    internal static void Burst(Vector2 at, Color tint, int count = 14)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < count; i++)
            Dust.NewDustPerfect(at, DustID.TintableDustLighted, Main.rand.NextVector2CircularEdge(5, 5),
                60, tint, 1.4f).noGravity = true;
    }

    private static readonly Dictionary<string, Texture2D> Textures = new();

    internal static void ClearCache() => Textures.Clear();

    internal static Texture2D Texture(string name)
    {
        if (!Textures.TryGetValue(name, out var texture))
            Textures[name] = texture = ModContent.Request<Texture2D>(Path + name, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        return texture;
    }

    internal static void Frame(SpriteBatch batch, string name, Vector2 at, Color color, float rotation,
        bool flip, int frames, int frame, Vector2 pivot)
    {
        Texture2D texture = Texture(name);
        if (flip)
            pivot.X = texture.Width - pivot.X;
        batch.Draw(texture, at - Main.screenPosition, texture.Frame(1, frames, 0, frame), color, rotation, pivot,
            1f, flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    internal static void Light(string name, Vector2 at, Color color, float rotation, float scale)
    {
        Texture2D tex = Texture(name);
        color.A = 0;
        Main.spriteBatch.Draw(tex, at - Main.screenPosition, null, color, rotation, tex.Size() * .5f, scale, 0, 0);
    }

    internal static void Punch(Vector2 at, string id, float strength)
    {
        if (Main.netMode != NetmodeID.Server)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, Main.rand.NextVector2Unit(), strength,
                8, 14, 1600f, "FracturedRefrain:Wyrm" + id));
    }

    internal static bool IntersectsLine(Rectangle target, Vector2 a, Vector2 b, float width)
    {
        float distance = 0;
        return Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), a, b, width, ref distance);
    }

    internal static void Line(SpriteBatch batch, Vector2 a, Vector2 b, Color tint, float thickness)
    {
        Vector2 delta = b - a;
        batch.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1),
            tint, delta.ToRotation(), new Vector2(0, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0);
    }

    internal static void Dashes(SpriteBatch batch, Vector2 a, Vector2 b, Color tint, float width)
    {
        float len = Vector2.Distance(a, b);
        Vector2 dir = (b - a).SafeNormalize(Vector2.UnitX);
        for (float i = 0; i < len; i += 24)
            Line(batch, a + dir * i, a + dir * Math.Min(i + 15, len), tint, width);
    }

    internal static void Arc(SpriteBatch batch, Vector2 at, float radius, Color tint, float thickness,
        float start = 0, float sweep = MathHelper.TwoPi)
    {
        int count = Math.Max(12, (int)(sweep * MathF.Sqrt(radius)));
        Vector2 last = at + start.ToRotationVector2() * radius;
        for (int i = 1; i <= count; i++)
        {
            Vector2 next = at + (start + sweep * i / count).ToRotationVector2() * radius;
            Line(batch, last, next, tint, thickness);
            last = next;
        }
    }

    internal static bool Band(Rectangle target, Vector2 center, float radius, float width, float exit = 0, float gap = 0)
    {
        if (gap > 0 && Math.Abs(MathHelper.WrapAngle((target.Center.ToVector2() - center).ToRotation() - exit)) < gap * .5f)
            return false;
        Vector2 nearest = Vector2.Clamp(center, target.TopLeft(), target.BottomRight());
        Vector2 far = Vector2.Max(center - target.TopLeft(), target.BottomRight() - center);
        float min = Math.Max(0, radius - width * .5f);
        float max = radius + width * .5f;
        return Vector2.DistanceSquared(nearest, center) <= max * max && far.LengthSquared() >= min * min;
    }
}

// Only the director and its server-owned projectiles can issue hostile shots.
// timeLeft is also the prediction clock for telegraphs between network snapshots.
public abstract class WyrmHazard : ModProjectile
{
    private int lifetime, battleId, epoch;
    private bool chargeSound, fireSound;
    private bool Valid => UndyingWyrmsWorldSystem.Current.ValidHazard(battleId, epoch);
    protected int Age { get; private set; }
    protected abstract int Duration { get; }
    protected virtual int Size => 18;
    protected virtual bool Stationary => false;
    protected virtual bool Dangerous => true;
    public override bool ShouldUpdatePosition() => !Stationary;
    public override bool? CanDamage() => Projectile.active && Valid && Dangerous ? null : false;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = Size;
        Projectile.hostile = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = this is UndyingLinkBeam or WeaveRuneSigil or UndyingShockwave or CinderCorridorPillar;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
    }

    public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
    {
        battleId = UndyingWyrmsWorldSystem.Current.BattleId;
        epoch = UndyingWyrmsWorldSystem.Current.AttackEpoch;
        // tML decrements timeLeft after damage but before drawing. Keep the final active frame visible.
        lifetime = Projectile.timeLeft = Duration + 1;
        Age = 0;
    }

    public override bool PreAI()
    {
        // A pending lethal hit blocks child spawns even before the director reaches its commit hook.
        if (!Valid || Projectile.timeLeft <= 1)
        {
            Projectile.Kill();
            return false;
        }
        Age = Math.Max(0, lifetime - Projectile.timeLeft);
        if (Main.netMode != NetmodeID.Server && Age == 0)
        {
            if (this is BlightBoneSpear)
                PlayOnce(2, SoundID.Item17 with { Volume = .48f, Pitch = .28f });
            else if (this is CinderBoneRing)
                PlayOnce(3, SoundID.Item74 with { Pitch = -.2f });
            else if (this is CinderFlameSpike && Projectile.ai[0] == 0)
                PlayOnce(4, SoundID.Item20 with { Pitch = -.36f, Volume = .5f });
        }
        return true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(battleId);
        writer.Write(epoch);
        writer.Write((ushort)Math.Clamp(lifetime, 0, ushort.MaxValue));
        writer.Write((ushort)Math.Clamp(Projectile.timeLeft, 0, ushort.MaxValue));
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        battleId = reader.ReadInt32();
        epoch = reader.ReadInt32();
        lifetime = reader.ReadUInt16();
        Projectile.timeLeft = reader.ReadUInt16();
        Age = Math.Max(0, lifetime - Projectile.timeLeft);
    }

    private static readonly (int Epoch, ulong Tick)[] LastSound = new (int, ulong)[5];

    protected void PlayOnce(int cue, SoundStyle sound)
    {
        if (Main.netMode == NetmodeID.Server || LastSound[cue] == (epoch, Main.GameUpdateCount))
            return;
        LastSound[cue] = (epoch, Main.GameUpdateCount);
        SoundEngine.PlaySound(sound, Projectile.Center);
    }

    protected void BeamSound(int wait, int slot)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        if (Age == 0 && !chargeSound)
        {
            chargeSound = true;
            PlayOnce(0, SoundID.Item29 with { Pitch = -.35f + .2f * slot, Volume = .55f });
        }
        if (Age == wait && !fireSound)
        {
            fireSound = true;
            PlayOnce(1, SoundID.Item122 with { Pitch = -.3f + .24f * slot, Volume = .8f });
        }
    }

    protected void Trail(int slot)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Color color = WyrmArt.Soul(slot);
        Lighting.AddLight(Projectile.Center, color.ToVector3() * .55f);
        Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted, -Projectile.velocity * .08f,
            80, color, 1.1f).noGravity = true;
    }
}
