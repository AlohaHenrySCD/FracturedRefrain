using FracturedRefrain.Content.Items.Consumables;
using FracturedRefrain.Common.Net;
using Terraria.GameContent.Bestiary;
using Terraria.GameContent.ItemDropRules;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Town;
using Terraria.Chat;
using Terraria.Localization;
using System;
using System.IO;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static System.MathF;

namespace FracturedRefrain.Content.NPCs.Bosses.AzureLoong;

[AutoloadBossHead]
public sealed partial class AzureLoong : ModNPC
{
    private enum Pose { Intro, Coil, GlideFlat, GlideVertical, CloudTransition, Defeated, Dissolving }

    private const int CloudBreak = 38, RevealEnd = 82, IntroDuration = 110;
    private bool seenFight, thunderPlayed, roarPlayed, cloudsSpoken;
    private float HeadReveal => State == Pose.Intro ? Smooth((Tick - CloudBreak) / 16f) : 1;

    private struct SpineNode
    {
        public Vector2 Position;
        public float Depth, Reveal;
    }

    private struct ClawState
    {
        public Vector2 Root, Elbow, Palm;
        public float Depth, Reveal;
    }

    private readonly SpineNode[] spine = new SpineNode[52];
    private readonly ClawState[] claws = new ClawState[4];
    private Vector2 slamTarget, glideCenter, glideEntry;
    private bool initialized, leavingGlide, nextVerticalGlide, clawBroken, hoverRight;
    private int HoverSide => hoverRight ? 1 : -1;
    private Vector2 RaisedOffset => new(155 * HoverSide, -132);
    internal bool BodyAttack => State == Pose.Coil;
    internal bool Coiling => State == Pose.Coil;
    private bool isSparring;
    private int absentTicks;
    internal bool Landed { get; private set; }
    internal bool PalmReady => initialized && Palm != Vector2.Zero;
    internal int Encounter { get; private set; }
    internal bool Defeated => State == Pose.Defeated;
    internal bool Fighting => !Defeated && State != Pose.Dissolving;
    internal bool StormPhase => Fighting && (State == Pose.CloudTransition || Charged);
    internal bool ClawBroken => clawBroken;
    internal Vector2 Palm => claws[1].Palm;
    private int Slam => Tick - (Tick < Pace(230) ? Pace(130) : Pace(330));
    private bool Slamming => Coiling && slamTarget != Vector2.Zero && Slam is >= -42 and < 69;
    private bool Raising => !clawBroken && Slamming && Slam < 0;
    internal bool Planted => !clawBroken && NPC.HasValidTarget && Slamming && Slam is >= 0 and < 60;
    // Only start waves that have time to reach the tail before the next pose.
    private int WaveTick => Duration - Tick + Tick % 150 >= 20 + (spine.Length - 2) * 2 ? Tick % 150 : -1;
    private bool Live(int i) => BodyAttack && AzureLoongRules.ChargedSegment(WaveTick, i);
    private const int Windup = AzureLoongRules.GlideWindup;
    private bool Gliding => State is Pose.GlideFlat or Pose.GlideVertical;
    private float GlideBlend => Gliding ? Smooth(Tick / 36f)
        : State == Pose.CloudTransition ? 0.78f * Cloud
        : leavingGlide ? 1 - Smooth(Tick / 48f) : 0;
    private int BreathFirst => Pace(40);
    private int BreathInterval => Pace(95);
    private int NextBreathTick => Tick <= BreathFirst ? BreathFirst : BreathFirst + ((Tick - BreathFirst + BreathInterval - 1) / BreathInterval) * BreathInterval;
    private float Breath => State == Pose.Coil && NextBreathTick < Duration
        ? Smooth(1 - (NextBreathTick - Tick) / (Charged ? 17f : 24f)) : 0;
    private Vector2 Forward => NPC.rotation.ToRotationVector2();
    private float CloudScale => 1f + 0.58f * Cloud;
    private float HeadScale => 0.95f * Scale * CloudScale * MathHelper.Lerp(0.62f, 1, HeadReveal);
    private Vector2 MouthOffset => HeadOffset(60, 28);
    private Vector2 Mouth => NPC.Center + NPC.velocity + MouthOffset;
    private Vector2 HeadOffset(float x, float y) =>
        new Vector2(x, Cos(NPC.rotation) < 0 ? -y : y).RotatedBy(NPC.rotation) * HeadScale;
    private Pose State => (Pose)(int)NPC.ai[0];
    private int Tick => (int)NPC.ai[1];
    internal bool Charged => NPC.ai[2] != 0;
    private float Clock => NPC.ai[3] * 0.045f;
    private float Scale => Charged ? 1.18f : 1f;
    private int Pace(int ticks) => Charged ? ticks * 7 / 10 : ticks;
    private int Duration => State switch
    {
        Pose.Intro => IntroDuration,
        Pose.Coil => Pace(450),
        Pose.GlideFlat or Pose.GlideVertical => AzureLoongRules.GlideTicks(State == Pose.GlideVertical, Charged),
        _ => 480
    };
    private float Progress => Math.Clamp(Tick / (float)Duration, 0, 1);
    private float Cloud => State == Pose.CloudTransition ? Smooth(Min(Tick, Duration - Tick) / 50f) : 0;
    private static float Smooth(float t) => MathHelper.SmoothStep(0, 1, Math.Clamp(t, 0, 1));

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers
        {
            Scale = 0.48f, PortraitScale = 0.8f
        });
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            LoadArtwork();
    }

    public override void SetBestiary(BestiaryDatabase database, BestiaryEntry entry)
    {
        entry.Info.Add(BestiaryDatabaseNPCsPopulator.CommonTags.SpawnConditions.Biomes.Sky);
        entry.Info.Add(new FlavorTextBestiaryInfoElement("Mods.FracturedRefrain.LoongStory.Bestiary"));
    }

    public override void SetDefaults()
    {
        SetHeadSize();
        if (!Main.dedServ && Main.netMode != NetmodeID.Server)
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/AzureLoong");
        NPC.lifeMax = 5000;
        NPC.value = Item.buyPrice(gold: 5);
        NPC.damage = 30;
        NPC.dontTakeDamage = true;
        NPC.defense = 10;
        NPC.knockBackResist = 0;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.netAlways = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit5;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    private void SetHeadSize(bool keepCenter = false)
    {
        Vector2 center = NPC.Center;
        NPC.width = Charged ? 170 : 144;
        NPC.height = Charged ? 122 : 104;
        if (keepCenter)
            NPC.Center = center;
    }

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        // Only incoming attacks use the larger silhouette. Keep the original contact box.
        npcHitbox = Utils.CenteredRectangle(NPC.Hitbox.Center.ToVector2(), Charged ? new Vector2(130, 94) : new Vector2(110, 80));
        return false;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // Anchored to Master / Legendary Skeletron tier (~9,180 HP measured in solo Master).
        NPC.lifeMax = (int)(NPC.lifeMax * 0.72f * balance * bossAdjustment);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(slamTarget);
        writer.WriteVector2(glideCenter);
        writer.WriteVector2(glideEntry);
        writer.Write(leavingGlide);
        writer.Write(nextVerticalGlide);
        writer.Write(clawBroken);
        writer.Write(hoverRight);
        writer.Write(isSparring);
        writer.Write(Encounter);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        slamTarget = reader.ReadVector2();
        glideCenter = reader.ReadVector2();
        glideEntry = reader.ReadVector2();
        leavingGlide = reader.ReadBoolean();
        nextVerticalGlide = reader.ReadBoolean();
        clawBroken = reader.ReadBoolean();
        hoverRight = reader.ReadBoolean();
        isSparring = reader.ReadBoolean();
        Encounter = reader.ReadInt32();
        if (Defeated)
            SetRestingDefaults();
        // SyncNPC sent the top left of the already resized head, even for a late join.
        SetHeadSize();
    }

    internal void BreakClaw()
    {
        clawBroken = true;
        NPC.netUpdate = true;
    }

    private void Enter(Pose next)
    {
        leavingGlide = Gliding || State == Pose.CloudTransition;
        if (next is not (Pose.GlideFlat or Pose.GlideVertical))
            slamTarget = Vector2.Zero;
        if (next == Pose.Coil)
        {
            NPC.TargetClosest(false);
            if (NPC.HasValidTarget)
                hoverRight = NPC.Center.X >= Main.player[NPC.target].Center.X;
        }
        NPC.ai[0] = (int)next;
        NPC.ai[1] = 0;
        NPC.netUpdate = true;
    }

    internal void BeginSpar()
    {
        isSparring = true;
        NPC.netUpdate = true;
    }

    public override bool CheckActive() => Fighting;

    public override bool CheckDead()
    {
        if (!isSparring && AzureLoongWorldSystem.Fate == AzureLoongFate.Slain)
            return true;

        NPC.life = 1;
        NPC.damage = 0;
        NPC.dontTakeDamage = true;
        NPC.velocity = Vector2.Zero;
        if (Main.netMode == NetmodeID.MultiplayerClient || Defeated || State == Pose.Dissolving)
            return false;

        if (isSparring || AzureLoongWorldSystem.Fate == AzureLoongFate.Spared)
        {
            const string key = "Mods.FracturedRefrain.Common.Loong.Praise";
            if (Main.netMode == NetmodeID.Server)
                ChatHelper.BroadcastChatMessage(NetworkText.FromKey(key), Color.Aquamarine);
            else
                Main.NewText(Language.GetTextValue(key), Color.Aquamarine);
            Dissolve();
        }
        else
        {
            AzureLoongWorldSystem.MarkPending();
            Fall();
        }
        return false;
    }

    private void Fall()
    {
        Enter(Pose.Defeated);
        NPC.ai[2] = 0;
        SetHeadSize(keepCenter: true);
        leavingGlide = false;
        NPC.velocity = Vector2.Zero;
        // A diving head can be inside a wall on the killing hit. Free the narrow landing probe.
        for (int i = 0; i < 48 && NPC.Top.Y > 32 &&
            Collision.SolidCollision(NPC.Bottom - new Vector2(14, 8), 28, 8); i++)
            NPC.position.Y -= 16;
        SetRestingDefaults();
    }

    private void SetRestingDefaults()
    {
        NPC.damage = 0;
        NPC.life = 1;
        NPC.boss = false;
        NPC.dontTakeDamage = NPC.friendly = true;
        Music = -1;
    }

    public override void BossHeadSlot(ref int index)
    {
        if (Defeated)
            index = -1;
    }

    public override bool CanChat() => Defeated && Landed && AzureLoongWorldSystem.CanRecall;

    public override string GetChat() => Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.Plea");

    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.Slay");
        button2 = Language.GetTextValue("Mods.FracturedRefrain.Common.Loong.Spare");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        if (CanChat())
            PacketHandler.Request(PacketType.AzureLoongFateChoice, firstButton ? AzureLoongFate.Slain : AzureLoongFate.Spared);
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        var slain = new LeadingConditionRule(new SlainCondition());
        slain.OnSuccess(ItemDropRule.BossBag(ModContent.ItemType<AzureLoongBag>()));
        var classic = new LeadingConditionRule(new Conditions.NotExpert());
        foreach (var rule in AzureLoongBag.Rewards())
            classic.OnSuccess(rule);
        slain.OnSuccess(classic);
        npcLoot.Add(slain);
    }

    private readonly struct SlainCondition : IItemDropRuleCondition
    {
        public bool CanDrop(DropAttemptInfo info) =>
            Main.netMode != NetmodeID.MultiplayerClient && AzureLoongWorldSystem.Fate == AzureLoongFate.Slain
            && info.npc.ModNPC is AzureLoong { isSparring: false };

        public bool CanShowItemDropInUI() => AzureLoongWorldSystem.Fate != AzureLoongFate.Spared;
        public string GetConditionDescription() => null;
    }

    private void Dissolve()
    {
        Enter(Pose.Dissolving);
        NPC.velocity = Vector2.Zero;
    }

    private void Rest()
    {
        NPC.damage = 0;
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.ai[1]++;
        NPC.velocity = Vector2.Zero;
        if (Defeated)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                absentTicks++;
                foreach (Player player in Main.ActivePlayers)
                    if (!player.dead && !player.ghost && player.WithinRange(NPC.Center, 1200))
                    {
                        absentTicks = 0;
                        break;
                    }

                if (absentTicks >= 300 || !AzureLoongWorldSystem.CanRecall)
                {
                    LoongOwner.Retire(NPC);
                    return;
                }
            }

            // A narrow probe lets the head settle on platforms as well as solid tiles.
            Vector2 feet = NPC.Bottom - new Vector2(14, 8);
            float fall = Collision.TileCollision(feet, new Vector2(0, Min(12f, 1f + Tick * 0.4f)), 28, 8).Y;
            if (NPC.Bottom.Y < Main.maxTilesY * 16 - 200)
                NPC.velocity.Y = fall;
            if (Landed != (NPC.velocity.Y == 0))
            {
                Landed = NPC.velocity.Y == 0;
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    NPC.netUpdate = true;
            }
            NPC.rotation = NPC.rotation.AngleLerp(HoverSide > 0 ? PI : 0, 0.1f);
            BuildPose(NPC.Center + NPC.velocity);
            return;
        }

        // Sparring disperses from the tail toward the head. A new observer
        // has no pose history and should not see a burst at the origin.
        if (Main.netMode != NetmodeID.Server && initialized && Tick <= 30)
        {
            int index = (30 - Tick) * (spine.Length - 1) / 29;
            Dust.NewDustPerfect(spine[index].Position, DustID.Electric, new Vector2(Sin(Tick), -2),
                0, Color.Aquamarine, 1.2f).noGravity = true;
        }
        if (Tick < 30 || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        BecomeTownNPC();
    }

    internal void BecomeTownNPC()
    {
        // Release the head slot first so even a full NPC array can accommodate the town form.
        LoongOwner.Retire(NPC);
        int town = ModContent.NPCType<AzureLoongTownNPC>();
        if (isSparring || NPC.AnyNPCs(town))
            return;

        int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Bottom.Y, town, Start: NPC.whoAmI);
        if (index >= Main.maxNPCs)
            return;
        Point feet = Main.npc[index].Bottom.ToTileCoordinates();
        Main.npc[index].UpdateHomeTileState(true, feet.X, feet.Y);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
    }

    public override void AI()
    {
        if (!Fighting)
        {
            Rest();
            return;
        }
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        // Vanilla boss requests carry no item context. Only the town interaction
        // can start a fight after the world has chosen mercy.
        if (authority && !AzureLoongWorldSystem.CanFight(isSparring))
        {
            // Recall only restores a conversation, even if the Wall fell while it was pending.
            if (!isSparring && AzureLoongWorldSystem.CanRecall && NPC.CountNPCS(Type) == 1)
            {
                if (!NPC.HasValidTarget)
                    NPC.TargetClosest(false);
                if (NPC.HasValidTarget)
                {
                    NPC.Bottom = Main.player[NPC.target].Bottom - new Vector2(0, 8);
                    Fall();
                    return;
                }
            }
            LoongOwner.Retire(NPC);
            return;
        }
        if (State == Pose.Intro)
            NPC.damage = 0;
        if (authority && !NPC.HasValidTarget)
        {
            NPC.TargetClosest(false);
            if (NPC.HasValidTarget)
            {
                if (slamTarget == Vector2.Zero)
                    hoverRight = NPC.Center.X >= Main.player[NPC.target].Center.X;
                NPC.netUpdate = true;
            }
        }
        if (!NPC.HasValidTarget)
        {
            NPC.damage = 0;
            NPC.velocity.Y -= 0.4f;
            NPC.EncourageDespawn(60);
            return;
        }

        Player player = Main.player[NPC.target];
        if (State == Pose.Intro && Tick == 0)
        {
            // Wait for the anchored spawn before starting the local animation.
            if (!authority)
                return;
            Encounter = LoongOwner.NextId();
            hoverRight = NPC.Center.X >= player.Center.X;
            NPC.Center = player.Center + new Vector2(215 * HoverSide, -165);
            NPC.velocity = Vector2.Zero;
            NPC.netUpdate = true;
        }
        NPC.ai[3]++;
        NPC.ai[1]++;
        if (authority)
        {
            if (!Charged && State is not (Pose.Intro or Pose.CloudTransition) && NPC.life <= NPC.lifeMax * 0.65f)
                Enter(Pose.CloudTransition);
            else if (Tick >= Duration)
            {
                if (State == Pose.CloudTransition)
                {
                    NPC.ai[2] = 1;
                    SetHeadSize(keepCenter: true);
                }
                if (State == Pose.Coil)
                {
                    Pose nextGlide = nextVerticalGlide ? Pose.GlideVertical : Pose.GlideFlat;
                    nextVerticalGlide = !nextVerticalGlide;
                    Enter(nextGlide);
                }
                else
                    Enter(Pose.Coil);
            }

            if (Gliding && Tick == 0)
            {
                hoverRight = NPC.Center.X >= player.Center.X;
                glideCenter = player.Center;
                glideEntry = NPC.Center - glideCenter - FigureEight(0, State == Pose.GlideVertical, HoverSide);
                NPC.netUpdate = true;
            }
            // Breaking the claw removes the strike but keeps both melee openings.
            if (State == Pose.Coil && Slam == -42)
            {
                slamTarget = player.Bottom - new Vector2(0, 18 * Scale);
                // A distant respawn or teleport must not stretch the arm across the map.
                // Limit the lock itself so the warning, palm and waves still agree.
                Vector2 reach = slamTarget + RaisedOffset - NPC.Center;
                if (reach.LengthSquared() > 420 * 420)
                    slamTarget = NPC.Center - RaisedOffset + reach.SafeNormalize(Vector2.UnitY) * 420;
                NPC.netUpdate = true;
            }
        }

        NPC.dontTakeDamage = State is Pose.Intro or Pose.CloudTransition;

        if (State == Pose.Intro)
        {
            NPC.velocity = Vector2.Zero;
            float angle = hoverRight ? PI : 0;
            float aim = MathHelper.WrapAngle((player.Center - NPC.Center).ToRotation() - angle);
            NPC.rotation = angle + Math.Clamp(aim, -0.78f, 0.78f) * Smooth((Tick - CloudBreak) / 36f);
        }
        else if (Gliding)
        {
            float t = Math.Clamp((Tick + 1f - Windup) / (Duration - Windup), 0, 1);
            Vector2 goal = glideCenter + FigureEight(t, State == Pose.GlideVertical, HoverSide)
                + glideEntry * (1 - Smooth((Tick + 1f) / Windup));
            NPC.velocity = goal - NPC.Center;
            if (Tick < Windup)
            {
                float windupRot = State == Pose.GlideVertical
                    ? (hoverRight ? PI - 0.6f : 0.6f)
                    : (hoverRight ? PI + 0.5f : -0.5f);
                NPC.rotation = NPC.rotation.AngleLerp(windupRot, 0.16f);
            }
            else if (NPC.velocity.LengthSquared() > 0.01f)
                NPC.rotation = NPC.velocity.ToRotation();
        }
        else if (State == Pose.CloudTransition)
        {
            // Roam flexibly behind the storm clouds with broad sweeps and vertical weaving.
            Vector2 roam = new(HoverSide * (460 * Sin(Tick * 0.028f) + 120 * Cos(Tick * 0.062f)),
                -265 - 95 * Cloud + 88 * Sin(Tick * 0.047f));
            Vector2 delta = player.Center + roam - NPC.Center;
            NPC.velocity = Vector2.Lerp(NPC.velocity, delta * (20f * AzureLoongRules.Pursuit / Max(170, delta.Length())), 0.12f);
            if (NPC.velocity.LengthSquared() > 1f)
                NPC.rotation = NPC.rotation.AngleLerp(NPC.velocity.ToRotation(), 0.14f);
        }
        else
        {
            Vector2 target = Slamming ? slamTarget : player.Center;
            // Let the first breath clear the mouth, then bow and hold over the fixed landing site.
            float bow = Smooth((Slam - 12) / 12f) * (1 - Smooth((Slam - 56) / 12f));
            // Both head sizes leave about 32 px beside the independent claw hitbox.
            Vector2 offset = Slamming
                ? Vector2.Lerp(RaisedOffset, new((Charged ? 116 : 104) * HoverSide, -72), bow)
                : new(160 * HoverSide, -108 + 10 * Sin(Clock));
            Vector2 delta = target + offset - NPC.Center;
            float speed = (Slamming ? 18 : Charged ? 21 : 15) * AzureLoongRules.Pursuit;
            NPC.velocity = Slamming && Slam >= 0
                ? delta * (speed / Max(45, delta.Length()))
                : Vector2.Lerp(NPC.velocity, delta * (speed / Max(180, delta.Length())), 0.16f);
            float baseAngle = hoverRight ? PI : 0f;
            float relAim = MathHelper.WrapAngle((target - NPC.Center).ToRotation() - baseAngle);
            float aim = baseAngle + Math.Clamp(relAim, -0.78f, 0.78f);
            NPC.rotation = NPC.rotation.AngleLerp(aim, 0.12f);
        }
        // Keep the synchronized lock until the raised head is clear of every player.
        if (authority && slamTarget != Vector2.Zero && !Slamming && HeadIsClear())
        {
            slamTarget = Vector2.Zero;
            NPC.netUpdate = true;
        }
        float impact = Gliding ? 1.25f : 1;
        NPC.damage = NPC.dontTakeDamage || slamTarget != Vector2.Zero
            ? 0 : (int)Round(NPC.defDamage * impact);
        NPC.spriteDirection = Cos(NPC.rotation) < 0 ? -1 : 1;
        BuildPose(NPC.Center + NPC.velocity);

        if (Main.netMode != NetmodeID.Server)
        {
            if (!seenFight)
                StartWatching();
            if (State == Pose.Intro)
                IntroEffects();
            if (State == Pose.CloudTransition && Tick < 60 && !cloudsSpoken && !isSparring &&
                AzureLoongWorldSystem.Fate == AzureLoongFate.None)
            {
                cloudsSpoken = true;
                SpeakNearby("Clouds");
            }
            if (Charged)
            {
                Vector2 spark = spine[Tick * 7 % spine.Length].Position;
                Dust.NewDustPerfect(spark, DustID.Electric, (Clock * 7).ToRotationVector2() * 3).noGravity = true;
            }
            if (Breath > 0)
            {
                Lighting.AddLight(Mouth, new Vector3(0.45f, 0.85f, 1) * Breath);
                Vector2 ray = (Tick * 2.4f).ToRotationVector2();
                Dust.NewDustPerfect(Mouth + ray * 24, DustID.Electric,
                    -ray * 3, Scale: Breath).noGravity = true;
            }
            if (Gliding && NPC.velocity.Length() > (Charged ? 13 : 9))
                Dust.NewDustPerfect(NPC.Center - Forward * 32 + Forward.RotatedBy(PI / 2) * (Tick % 2 == 0 ? 23 : -23),
                    Tick % 3 == 0 ? DustID.GoldFlame : DustID.Electric, -NPC.velocity * 0.32f).noGravity = true;
        }

        if (!authority)
            return;

        if (NPC.ai[3] == 1)
        {
            int id = NPC.NewNPC(NPC.GetSource_FromAI(), (int)Palm.X, (int)Palm.Y,
                ModContent.NPCType<AzureLoongClawHitbox>(), ai0: NPC.whoAmI, ai1: Encounter);
            if (id < Main.maxNPCs)
                Main.npc[id].netUpdate = true;
        }
        if (BodyAttack && Tick == 1)
            Shoot<LoongTailSweep>(NPC.Center, Vector2.Zero, AzureLoongRules.SweepDamage, NPC.whoAmI);

        if (State == Pose.CloudTransition && Tick is 85 or 215 or 345)
            Storm(player.Center);
        if (State != Pose.Coil)
            return;
        if (!clawBroken && Slam == 0)
            for (int side = -1; side <= 1; side += 2)
                Shoot<LoongGroundWave>(Palm, Vector2.UnitX * side * AzureLoongRules.GroundWaveSpeed(Charged),
                    AzureLoongRules.GroundDamage, Charged ? 1 : 0);

        int nodeType = ModContent.NPCType<LoongThunderNode>();
        if (Tick >= BreathFirst && (Tick - BreathFirst) % BreathInterval == 0)
        {
            // Keep at most 3 active nodes by retiring the oldest one instead of stalling further spawns.
            int activeCount = 0;
            int oldestIndex = -1;
            float oldestAge = -1f;
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC candidate = Main.npc[n];
                if (candidate.active && candidate.type == nodeType && candidate.ai[0] == NPC.whoAmI && candidate.ai[3] == Encounter)
                {
                    activeCount++;
                    if (candidate.ai[1] > oldestAge)
                    {
                        oldestAge = candidate.ai[1];
                        oldestIndex = n;
                    }
                }
            }
            if (activeCount >= 3 && oldestIndex >= 0)
            {
                LoongOwner.Retire(Main.npc[oldestIndex]);
            }

            int shotIndex = (Tick - BreathFirst) / BreathInterval;
            Vector2 offset = (shotIndex % 3) switch
            {
                1 => new(-112, -6),
                2 => new(112, -6),
                _ => new(0, -122)
            };
            Vector2 aim = player.Center + offset - Mouth;
            // The 37 moving ticks integrate to 18.5 times launch velocity.
            Vector2 velocity = aim * (1 / Max(18.5f, aim.Length() / 16));
            int id = NPC.NewNPC(NPC.GetSource_FromAI(), (int)Mouth.X, (int)Mouth.Y, nodeType,
                ai0: NPC.whoAmI, ai2: LoongOwner.NextId() * (Charged ? -1 : 1), ai3: Encounter);
            if (id < Main.maxNPCs)
            {
                Main.npc[id].Center = Mouth;
                Main.npc[id].velocity = velocity;
                Main.npc[id].netUpdate = true;
            }
        }
    }

    private bool HeadIsClear()
    {
        Rectangle clearance = Utils.CenteredRectangle(NPC.Center + NPC.velocity, NPC.Size + new Vector2(32));
        foreach (Player player in Main.ActivePlayers)
            if (!player.dead && !player.ghost && clearance.Intersects(player.Hitbox))
                return false;
        return true;
    }

    private void SpeakNearby(string line)
    {
        if (Main.LocalPlayer.WithinRange(NPC.Center, 1600))
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.LoongStory." + line), Color.Aquamarine);
    }

    private void StartWatching()
    {
        // Consume historical cues on the first snapshot, including mid-intro joins.
        seenFight = true;
        thunderPlayed = State != Pose.Intro || Tick > 2;
        roarPlayed = State != Pose.Intro || Tick > CloudBreak;
        cloudsSpoken = State == Pose.CloudTransition || Charged;
    }

    private void IntroEffects()
    {
        if (!thunderPlayed && Tick < CloudBreak)
        {
            SoundEngine.PlaySound(SoundID.Thunder with { Pitch = -0.35f }, NPC.Center);
            thunderPlayed = true;
        }
        if (!roarPlayed && Tick >= CloudBreak && Tick < RevealEnd)
        {
            SoundEngine.PlaySound(SoundID.Roar, NPC.Center);
            SpeakNearby(isSparring ? "Spar" : AzureLoongWorldSystem.Fate == AzureLoongFate.Slain ? "Echo" : "Arrival");
            roarPlayed = true;
        }
        if (Tick < RevealEnd && Tick % 3 == 0)
        {
            Vector2 ray = (Tick * 2.4f).ToRotationVector2();
            Dust.NewDustPerfect(NPC.Center + ray * new Vector2(130, 62),
                Tick % 9 == 0 ? DustID.Electric : DustID.Smoke, -ray * 2).noGravity = true;
        }
        if (Tick >= CloudBreak && Tick < CloudBreak + 10)
            Lighting.AddLight(NPC.Center, new Vector3(0.6f, 1.2f, 1.5f) * (1 - (Tick - CloudBreak) / 10f));
    }

    private static Vector2 FigureEight(float t, bool vertical, int side)
    {
        float u = t * MathHelper.TwoPi - PI / 4;
        float angle = u + 0.22f * (1 + Sin(2 * u));
        // Mirror horizontally so a dragon on the right starts its figure-8 from the right side.
        int mirror = -side;
        return vertical
            ? new Vector2(mirror * 220 * Sin(2 * angle), -380 * Sin(angle) - 45)
            : new Vector2(mirror * 520 * Sin(angle), 210 * Sin(2 * angle));
    }

    private void Shoot<T>(Vector2 from, Vector2 velocity, int damage, float ai = 0) where T : ModProjectile
    {
        Projectile.NewProjectile(NPC.GetSource_FromAI(), from, velocity, ModContent.ProjectileType<T>(),
            damage, 0, Main.myPlayer, ai, NPC.ai[0], Encounter);
    }

    private void Storm(Vector2 target)
    {
        float anchor = spine[8].Position.X;
        float[] xs = { target.X, anchor - 280, anchor + 280, 0, 0, 0 };
        // Keep the two body lanes on opposite sides even if the target outruns the head.
        xs[1] = Min(xs[1], target.X - 120);
        xs[2] = Max(xs[2], target.X + 120);
        for (int i = 3; i < xs.Length; i++)
        {
            int start = Main.rand.Next(25);
            for (int j = 0; j < 25; j++)
            {
                float x = target.X + ((start + j) % 25 - 12) * 60;
                int k = 0;
                while (k < i && Abs(x - xs[k]) >= 120)
                    k++;
                if (k == i)
                {
                    xs[i] = x;
                    break;
                }
            }
        }
        foreach (float x in xs)
            Shoot<LoongLightningStrike>(new(x, target.Y), Vector2.Zero, AzureLoongRules.StrikeDamage);
    }

    private void BuildPose(Vector2 head)
    {
        float glide = GlideBlend;
        int facing = Cos(NPC.rotation) >= 0 ? 1 : -1;
        Vector2 p = head;
        float lastIdx = spine.Length - 1f;
        for (int i = 0; i < spine.Length; i++)
        {
            float t = i / lastIdx;
            float wave = t * 3.5f * PI - Clock;
            if (i > 0)
            {
                // Vertically stretched yet horizontally compact traditional loong bends,
                // paired with a longer 52-node arc so the deeper waves stay graceful.
                float dip = Sin(3.6f * PI * t + 0.16f * Sin(Clock));
                Vector2 idealBack = new Vector2(-facing * 0.68f, dip * 1.55f).SafeNormalize(-Forward);
                float neckBlend = Smooth((i - 3) / 6f);
                Vector2 back = (-Forward).ToRotation().AngleLerp(idealBack.ToRotation(), neckBlend).ToRotationVector2();
                if (initialized && glide > 0)
                {
                    Vector2 follow = (spine[i].Position - p).SafeNormalize(-Forward);
                    follow = follow.RotatedBy(0.012f * Sin(wave));
                    back = back.ToRotation().AngleLerp(follow.ToRotation(), glide).ToRotationVector2();
                }
                p += back * ((19.5f - 8.5f * t * t * t) * CloudScale);
            }
            Vector2 position = p;
            if (Defeated)
            {
                float bend = t * 2.6f * PI;
                Vector2 coil = head + new Vector2(HoverSide * (155 * (1 - Cos(bend)) + t * 55),
                    8 - 18 * Sin(bend) - t * 12);
                position = Vector2.Lerp(position, coil, Smooth(Tick / 48f));
            }
            if (initialized && State == Pose.CloudTransition && Tick < 30 && i > 5)
                position = Vector2.Lerp(spine[i].Position, position, 0.12f + 0.88f * Smooth(Tick / 30f));
            // The neck trails the head by six ticks. The tail clears the clouds at RevealEnd.
            float reveal = State == Pose.Intro ? Smooth((Tick - CloudBreak - 6 - 26 * t) / 12f) : 1;
            spine[i] = new SpineNode
            {
                Position = position,
                Depth = MathHelper.Lerp(1, Min(1, Cloud + 0.24f * t * (1 + Sin(wave))), reveal),
                Reveal = reveal
            };
        }
        initialized = true;

        for (int i = 0; i < claws.Length; i++)
        {
            bool front = i < 2;
            // Anchor front pair at the chest bend right beneath the head, rear pair at the waist bend.
            int joint = front ? 10 : 33;
            int pairSide = i % 2 == 0 ? -1 : 1;
            Vector2 back = (spine[joint + 1].Position - spine[joint - 1].Position).SafeNormalize(-Forward);
            Vector2 fwd = new(facing, 0);
            Vector2 down = Vector2.UnitY;
            Vector2 root = spine[joint].Position;
            float reach = Scale * (1 - 0.3f * spine[joint].Depth) * (1 - 0.32f * glide);
            float sway = 5 * Sin(Clock + i);
            Vector2 elbow, palm;
            if (front)
            {
                // Both front claws sit beneath the head at the chest bend, reaching toward the head's facing.
                float yOff = i == 0 ? -12 : 24;
                elbow = root + (fwd * (24 + 6 * pairSide) + down * (14 + yOff * 0.5f) + back * (18 * glide)) * reach;
                palm = elbow + (fwd * 38 + down * (yOff * 0.65f + sway) + back * (24 * glide)) * reach;
            }
            else
            {
                // Both rear claws extend downward/slightly forward from the belly of the waist bend.
                elbow = root + (fwd * (8 * pairSide) + down * 30 + back * (22 * glide)) * reach;
                palm = elbow + (fwd * (18 + 10 * pairSide) + down * (24 + sway) + back * (28 * glide)) * reach;
            }
            if (!clawBroken && i == 1 && Slamming)
            {
                float weight = Smooth((Slam + 42) / 32f) * (1 - Smooth((Slam - 60) / 9f));
                Vector2 raised = slamTarget - new Vector2(75 * facing, 206);
                palm = Vector2.Lerp(palm, Vector2.Lerp(raised, slamTarget, Smooth((Slam + 10) / 10f)), weight);
                // The chest sits well behind the snout. Keep the planted palm and both waves
                // on the telegraphed spot even as the neck bends toward it.
                elbow = Vector2.Lerp(elbow, Vector2.Lerp(root, palm, 0.55f) - new Vector2(24 * facing, 64), weight);
            }
            if (Defeated)
            {
                elbow = root + new Vector2(-14 * facing, 10);
                palm = root + new Vector2(18 * facing, 18);
            }
            claws[i] = new ClawState
            {
                Root = root, Elbow = elbow, Depth = spine[joint].Depth,
                Reveal = spine[joint].Reveal, Palm = palm
            };
        }
    }

    private float Radius(int i) => (24 - 14 * Pow(i / (spine.Length - 1f), 3)) * Scale
        * MathHelper.Lerp(1 - 0.3f * spine[i].Depth, CloudScale, Cloud);

    internal bool HitsBody(Rectangle box)
    {
        if (!initialized || !BodyAttack || !NPC.HasValidTarget)
            return false;
        float point = 0;
        for (int i = 2; i < spine.Length; i++)
            if (Live(i) && Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), spine[i - 1].Position,
                spine[i].Position, Radius(i) * 2, ref point))
                return true;
        return false;
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (NPC.IsABestiaryIconDummy)
            return true;
        if (!initialized || (Fighting && !NPC.HasValidTarget) || State == Pose.Dissolving && Tick >= 30)
            return false;

        Texture2D orb = thunderOrb.Value;
        Texture2D body = scales.Value, goldBody = giltScales.Value, tail = plume.Value;
        Texture2D limb = leg.Value, claw = talon.Value;
        Color cream = new(255, 222, 140);
        LoongBrush brush = new(batch, screenPos, orb);
        bool fading = State == Pose.Dissolving;
        float Fade(int joint) => fading ? 1 - Smooth((Tick - 22 * (1 - joint / 51f)) / 8f) : 1;

        void Arc(Vector2 a, Vector2 b, float seed)
        {
            Vector2 last = a;
            for (int k = 1; k <= 5; k++)
            {
                Vector2 next = Vector2.Lerp(a, b, k / 5f);
                if (k < 5)
                    next += (seed + k * 2.3f + Tick / 3).ToRotationVector2() * 9;
                brush.Stroke(last, next, 5, Color.DeepSkyBlue * 0.6f);
                brush.Stroke(last, next, 2, Color.LightCyan);
                last = next;
            }
        }

        // Soften the giant silhouette only while the dragon is intangible in the clouds.
        Color silhouette = new(10, 14, 22, 255);
        float cloudDepth = Cloud;
        Color Shade(float light) => Color.Lerp(new Color(light, light, light, 1f), silhouette, cloudDepth)
            * (1 - 0.38f * cloudDepth);

        void Limb(int i)
        {
            ClawState c = claws[i];
            float reveal = c.Reveal * Fade(i < 2 ? 10 : 33);
            if (reveal <= 0)
                return;
            bool far = i % 2 == 0;
            float size = Scale * (i < 2 ? 1 : 0.85f) * MathHelper.Lerp(1 - 0.3f * c.Depth, CloudScale, Cloud);
            Color tint = Shade((1 - 0.55f * c.Depth) * (far ? 0.68f : 1)) * reveal;

            void Link(Vector2 a, Vector2 b, float thickness)
            {
                Vector2 d = b - a;
                batch.Draw(limb, (a + b) * 0.5f - screenPos, null, tint, d.ToRotation(),
                    limb.Size() / 2, new Vector2((d.Length() + 12 * size) / limb.Width, thickness * size),
                    far ? SpriteEffects.FlipVertically : SpriteEffects.None, 0);
            }

            Link(c.Root, c.Elbow, 1);
            Link(c.Elbow, c.Palm, 0.82f);
            float angle = (c.Palm - c.Elbow).ToRotation() - MathHelper.PiOver2;
            if (i == 1 && (Raising || Planted))
            {
                Color glow = Raising ? new Color(130, 210, 255, 0) : new Color(190, 150, 60, 0);
                for (int j = 0; j < 6; j++)
                    batch.Draw(claw, c.Palm - screenPos + (j * PI / 3).ToRotationVector2() * 3, null,
                        glow * 0.48f, angle, new Vector2(32, 22), size * 0.8f,
                        c.Palm.X < c.Elbow.X ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
            }
            batch.Draw(claw, c.Palm - screenPos, null, tint, angle, new Vector2(32, 22), size * 0.8f,
                (c.Palm.X < c.Elbow.X) ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
            if (i == 1 && Raising)
            {
                float wind = Smooth((Slam + 42) / 32f);
                brush.Trail(c.Elbow, c.Palm, 36, Frost * (0.68f * wind));
                brush.Light(c.Palm, 118, Frost * (0.5f * wind));
            }
            if (i == 1 && Planted && Slam < 8)
                brush.Light(c.Palm, 94, Amber * (1 - Slam / 8f), true);
        }

        void Body(bool behind)
        {
            if ((State == Pose.Intro && Tick < CloudBreak + 6) || (!behind && cloudDepth >= 0.4f))
                return;
            float distance = 0;
            float previousRadius = Radius(spine.Length - 1);
            for (int i = spine.Length - 1; i > 0; i--)
            {
                SpineNode node = spine[i];
                float reveal = node.Reveal * Fade(i);
                bool visible = reveal > 0 && (node.Depth >= 0.4f) == behind;

                Vector2 a = spine[i - 1].Position, b = node.Position;
                Vector2 after = spine[Math.Min(i + 1, spine.Length - 1)].Position;
                float r = previousRadius;
                previousRadius = Radius(i - 1);
                float light = 1 - node.Depth * 0.55f;
                bool gold = Live(i);
                Color tint = Shade(gold ? 1 : light) * reveal;
                Vector2 dir = (b - a).SafeNormalize(Vector2.UnitX);

                SpriteEffects flip = dir.X < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
                Vector2 bodyOrigin = new(28, dir.X < 0 ? 26 : 34);
                // Both sprites face tailward (+X). The tuft is decorative beyond the last hit segment.
                if (visible && i == spine.Length - 1)
                    batch.Draw(tail, b - screenPos, null, tint, dir.ToRotation(),
                        new Vector2(12, 30), r / 19f, flip, 0);

                // Carry unused spacing across joints so short links don't stack extra scales.
                float length = Vector2.Distance(a, b);
                while (distance < length)
                {
                    float radius = MathHelper.Lerp(r, previousRadius, distance / length);
                    if (visible)
                        batch.Draw(gold ? goldBody : body, b - dir * distance - screenPos, null, tint,
                            dir.ToRotation(), bodyOrigin, radius / 24f, flip, 0);
                    distance += radius * 28 / 24;
                }
                distance -= length;
                if (visible && Vector2.Dot(dir, (after - b).SafeNormalize(dir)) < 0.65f)
                    batch.Draw(gold ? goldBody : body, b - screenPos, null, tint, dir.ToRotation(),
                        bodyOrigin, r / 24f, flip, 0);
                Vector2 dorsal = new Vector2(-dir.Y, dir.X) * (dir.X < 0 ? 1f : -1f);
                if (visible && gold)
                {
                    brush.Stroke(a, b, r, Color.Gold * 0.52f);
                    Arc(a + dorsal * (r * 0.55f), b + dorsal * (r * 0.55f), i);
                }
                // Small, travelling eddies leave the gold danger segments distinct.
                else if (visible && Charged && Fighting && i >= 2 && (i + Tick / 4) % 7 == 0)
                    brush.Trail(spine[i - 2].Position + dorsal * r, b + dorsal * r, 15, Frost * 0.62f);
            }
        }

        void Layer(bool behind)
        {
            for (int i = 0; i < claws.Length; i += 2)
                if ((claws[i].Depth >= 0.4f) == behind)
                    Limb(i);
            Body(behind);
            for (int i = 1; i < claws.Length; i += 2)
                if ((claws[i].Depth >= 0.4f) == behind)
                    Limb(i);
        }

        Vector2 Head(float x, float y) => NPC.Center + HeadOffset(x, y);
        void DrawHeadGroup()
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 last = Head(58, 10 + side * 4);
                for (int i = 1; i <= 18; i++)
                {
                    Vector2 next = Head(58 - 9 * i, 10 + i * 2f + side * (5 + i * 1.1f) +
                        i * Sin(i * 0.4f - Clock * 2 + side) * 0.72f);
                    brush.Stroke(last, next, 2 * CloudScale, Color.Lerp(cream, silhouette, Cloud) * (HeadReveal * Fade(0)));
                    last = next;
                }
            }
            bool roaring = Breath > 0.15f || (!clawBroken && State == Pose.Coil && Slam is >= -36 and < 12)
                || State == Pose.CloudTransition || (State == Pose.Intro && Tick < RevealEnd);
            Texture2D head = Gliding ? diveHead.Value
                : roaring ? roarHead.Value
                : TextureAssets.Npc[Type].Value;
            SpriteEffects headFlip = Cos(NPC.rotation) < 0 ? SpriteEffects.FlipVertically : SpriteEffects.None;
            void DrawHead(Texture2D texture, Color tint) =>
                batch.Draw(texture, NPC.Center - screenPos, null, tint * Fade(0), NPC.rotation, head.Size() / 2, HeadScale, headFlip, 0);

            DrawHead(head, Shade(0.4f + 0.6f * HeadReveal) * HeadReveal);
            if (State == Pose.Intro || (!Gliding && !roaring))
                DrawHead(glowMask.Value, Color.White * (HeadReveal * (Defeated ? 0.32f : 1)));
            else if (Cloud > 0.1f)
                DrawHead(glowMask.Value, new Color(210, 190, 120, 0) * (0.35f * Cloud));
        }

        DrawCloudBanks(batch, screenPos, brush);
        if (State == Pose.Intro && Tick <= CloudBreak)
            return false;
        Layer(true);
        if (Cloud > 0.05f)
            DrawHeadGroup();
        Layer(false);

        if (Gliding && Tick < Windup)
        {
            Vector2 last = NPC.Center;
            for (int i = 1; i <= 16; i++)
            {
                Vector2 next = glideCenter + FigureEight(i / 96f, State == Pose.GlideVertical, HoverSide);
                brush.Stroke(last, next, 3, Color.LightCyan * 0.65f);
                if (i % 4 == 0)
                    Arc(last, next, i);
                last = next;
            }
        }
        if (Cloud <= 0.05f)
            DrawHeadGroup();
        DrawConductors(brush);
        if (Breath > 0)
            batch.Draw(orb, NPC.Center + MouthOffset - screenPos, null, Color.White * Breath, Clock,
                orb.Size() / 2, Scale * Breath, SpriteEffects.None, 0);
        if ((BodyAttack && WaveTick is >= 0 and < 20) || (Gliding && Tick < Windup))
        {
            batch.Draw(orb, Head(16, -2) - screenPos, null, new Color(255, 210, 75, 0),
                Clock, orb.Size() / 2, Scale * 0.58f, SpriteEffects.None, 0);
            Arc(Head(-44, -32), Head(16, -2), 5);
        }
        if (Charged && Fighting)
            brush.Trail(Head(-42, -34), Head(16, -2), 21, Frost * 0.72f);
        return false;
    }
}
