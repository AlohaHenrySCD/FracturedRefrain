using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

[AutoloadBossHead]
public sealed class CrimsonSeamTailor : ModNPC
{
    internal Act Phase => (Act)(int)NPC.ai[0];
    internal int Tick => (int)NPC.ai[1];
    internal bool Chain => NPC.ai[2] == 1;
    internal int Encounter => (int)NPC.ai[3];
    internal bool InPursuit => Phase is Act.Hunt or Act.Cross;
    internal bool Fighting => InPursuit || Phase == Act.Cage;
    internal bool Woven => Phase is Act.Cross or Act.Cage;
    internal TailorPattern Pattern => new(Phase, Tick);
    internal Vector2 Focus, Echo, DashAxis;
    internal int SealTime, EchoTime, DashTime;
    internal int BrokenAt { get; private set; } = -1;
    internal bool Open => BrokenAt >= 0;
    internal int StitchEnd => Open ? Math.Min(BrokenAt + TailorRules.Recoil, TailorRules.Weave) : TailorRules.Weave;
    private int absent, knotWait;
    private bool resolved;
    private bool AtFloor => NPC.life <= TailorRules.Floor(Phase, NPC.lifeMax);
    private static bool Authority => Main.netMode != NetmodeID.MultiplayerClient;
    private Player NearestFighter() => TailorWorld.Nearest(InPursuit ? NPC.Center : Focus, TailorRules.Radius);

    public override void SetDefaults()
    {
        NPC.width = 80;
        NPC.height = 112;
        NPC.lifeMax = TailorRules.Life;
        NPC.damage = TailorRules.Contact;
        NPC.defense = 36;
        NPC.knockBackResist = 0;
        NPC.boss = NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
        NPC.lavaImmune = true;
        NPC.aiStyle = -1;
        NPC.npcSlots = 10;
        NPC.value = Item.buyPrice(gold: 15);
        if (Main.netMode != NetmodeID.Server)
            Music = MusicID.Boss5;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)(NPC.lifeMax * balance);

    public override void ModifyNPCLoot(NPCLoot loot) => WorkshopLoot.Personal<CrimsonThreadShard>(loot);

    public override void BossLoot(ref int potionType) => potionType = ItemID.SuperHealingPotion;

    public override bool CheckActive() => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => Fighting && DashTime > 0;
    public override bool CanHitNPC(NPC target) => false;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.WriteVector2(Focus);
        writer.WriteVector2(Echo);
        writer.WriteVector2(DashAxis);
        writer.Write((short)SealTime);
        writer.Write((byte)EchoTime);
        writer.Write((byte)DashTime);
        writer.Write((short)BrokenAt);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Focus = reader.ReadVector2();
        Echo = reader.ReadVector2();
        DashAxis = reader.ReadVector2();
        SealTime = reader.ReadInt16();
        EchoTime = reader.ReadByte();
        DashTime = reader.ReadByte();
        BrokenAt = reader.ReadInt16();
        ApplyPhase();
    }

    private void ApplyPhase()
    {
        NPC.dontTakeDamage = TailorRules.Locked(Phase) || AtFloor;
        NPC.defense = Phase == Act.Stunned ? 0 : NPC.defDefense;
        NPC.damage = Fighting && DashTime > 0 ? NPC.defDamage : 0;
    }

    private void Enter(Act act)
    {
        NPC.ai[0] = (int)act;
        NPC.ai[1] = act == Act.Cross ? -TailorRules.Turn : 0;
        DashTime = EchoTime = 0;
        DashAxis = Vector2.Zero;
        NPC.velocity = Vector2.Zero;
        if (act is Act.Cross or Act.Stitch or Act.Curtain)
        {
            if (act != Act.Cross)
            {
                NPC.life = TailorRules.Floor(act, NPC.lifeMax);
                Vector2 center = act == Act.Stitch ? NPC.Center : Focus;
                Focus = TailorWorld.Nearest(center, TailorRules.Radius)?.Center ?? center;
                BrokenAt = -1;
                SealTime = 0;
            }
            foreach (Projectile shot in Main.ActiveProjectiles)
                if (shot.ModProjectile is TailorThread thread && thread.BelongsTo(this))
                    shot.Kill();
        }
        ApplyPhase();
        NPC.netUpdate = true;
    }

    // HitEffect also runs on the server for vanilla strike packets, before checkDead.
    public override void HitEffect(NPC.HitInfo hit)
    {
        if (!Authority || resolved)
            return;
        if (Fighting && !NPC.dontTakeDamage && SealTime >= TailorRules.Seal && hit.Damage >= 180 && !hit.InstantKill &&
            NearestFighter() is Player p)
        {
            NPC.life = Math.Min(NPC.lifeMax, NPC.life + hit.Damage);
            SealTime = DashTime = 0;
            int beat = Pattern.DashFrame;
            if (beat is >= TailorRules.Telegraph and < TailorRules.Dash)
                NPC.ai[1] -= beat;
            DashAxis = Vector2.Zero;
            ApplyPhase();
            Echo = NPC.Center;
            EchoTime = 25;
            NPC.Center = p.Center + new Vector2(p.direction * -380, -240);
            NPC.velocity = Vector2.Zero;
            Cut(p.Center, NPC.DirectionTo(p.Center), ThreadKind.Cut);
            NPC.netUpdate = true;
        }
        CheckGate();
    }

    private void CheckGate()
    {
        if (TailorRules.Locked(Phase) || AtFloor)
        {
            NPC.life = TailorRules.Floor(Phase, NPC.lifeMax);
            if (!NPC.dontTakeDamage)
            {
                NPC.dontTakeDamage = true;
                NPC.netUpdate = true;
            }
            // Keep the release and reattachment visible without waiting out a spent stun.
            if (Phase == Act.Stunned && Tick is >= 22 and < TailorRules.Reattach)
            {
                NPC.ai[1] = TailorRules.Reattach;
                NPC.netUpdate = true;
            }
        }
        Act next = TailorRules.Gate(Phase, Tick, NPC.life, NPC.lifeMax);
        if (next != Phase)
            Enter(next);
    }

    public override bool CheckDead()
    {
        if (resolved)
            return true;
        if (Authority)
            CheckGate();
        NPC.life = TailorRules.Floor(Phase, NPC.lifeMax);
        return false;
    }

    public override void OnKill()
    {
        if (Authority && resolved)
            TailorWorld.Complete(Chain, Focus, Encounter);
    }

    public override void AI()
    {
        if (Authority)
        {
            Player player = NearestFighter();
            if (player == null)
            {
                // Nobody saw the end of this warning. A returning player must see a fresh one.
                if (absent == 0)
                {
                    if (Fighting && Pattern.DashFrame is >= TailorRules.Telegraph and < TailorRules.Dash)
                        NPC.ai[1] -= Pattern.DashFrame;
                    DashAxis = NPC.velocity = Vector2.Zero;
                    DashTime = NPC.damage = 0;
                    NPC.target = Main.maxPlayers;
                    NPC.netUpdate = true;
                }
                if (++absent >= 120)
                    Withdraw();
                return;
            }
            if (absent > 0 || NPC.target != player.whoAmI)
                NPC.netUpdate = true;
            absent = 0;
            NPC.target = player.whoAmI;
        }
        NPC.ai[1]++;
        if (Authority)
            CheckGate();
        if (DashTime > 0)
            DashTime--;
        if (EchoTime > 0)
            EchoTime--;
        if (Fighting && Tick > 0 && SealTime < TailorRules.Seal)
            SealTime++;
        ApplyPhase();
        if (Main.netMode != NetmodeID.Server)
            TailorView.Update(this);
        if (!Authority)
        {
            if (NPC.HasValidTarget && Fighting)
                Dance(Main.player[NPC.target]);
            else if (Phase is Act.Stitch or Act.Curtain)
                Hover(Focus - Vector2.UnitY * (Phase == Act.Stitch ? 245 : 150));
            return;
        }

        if (Tick % 20 == 0 || SealTime == TailorRules.Seal - 1)
            NPC.netUpdate = true;
        switch (Phase)
        {
            case Act.Hunt:
            case Act.Cross:
            case Act.Cage:
                Dance(Main.player[NPC.target]);
                break;
            case Act.Stitch:
                Hover(Focus - Vector2.UnitY * 245);
                if (Tick == 1 && !SpawnKnot())
                {
                    NPC.ai[1] = 0;
                    if (++knotWait >= 120)
                        Withdraw();
                    break;
                }
                if (Tick >= StitchEnd)
                    Enter(TailorRules.ResolveStitch(Open));
                break;
            case Act.Sever:
                // Leave the boss locked until the failed weave has actually struck.
                if (Tick == 1)
                    Fire(ThreadKind.Execution, Focus, Vector2.Zero, TailorRules.Doom);
                if (Tick >= 15)
                    Enter(Act.Cage);
                break;
            case Act.Stunned:
                if (Tick >= TailorRules.StunDuration)
                    Enter(Act.Cage);
                break;
            case Act.Curtain:
                Hover(Focus - Vector2.UnitY * 150);
                if (Tick >= TailorRules.Weave)
                    Enter(Act.Shatter);
                break;
            case Act.Shatter:
                if (Tick >= 36)
                {
                    // Include allies who helped with the knot but never struck the boss itself.
                    if (Main.netMode == NetmodeID.Server)
                        foreach (Player ally in Main.ActivePlayers)
                            if (TailorWorld.Alive(ally) && ally.Distance(Focus) <= TailorRules.Radius)
                                NPC.playerInteraction[ally.whoAmI] = true;
                    resolved = true;
                    NPC.dontTakeDamage = false;
                    NPC.life = 0;
                    NPC.checkDead();
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                }
                break;
        }
    }

    private void Withdraw()
    {
        NPC.active = false;
        NPC.netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
    }

    private bool SpawnKnot()
    {
        int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)Focus.X, (int)Focus.Y,
            ModContent.NPCType<StarKnot>(), ai0: NPC.whoAmI, ai1: Encounter);
        if (index >= Main.maxNPCs)
            return false;
        Main.npc[index].Center = Focus;
        Main.npc[index].netUpdate = true;
        return true;
    }

    internal void BreakKnot()
    {
        if (Authority && !Open && TailorRules.CanBreak(Phase, Tick))
        {
            BrokenAt = Tick;
            NPC.netUpdate = true;
        }
    }

    private void Hover(Vector2 destination, float speed = 1)
    {
        Vector2 delta = destination - NPC.Center;
        float targetSpeed = speed * Math.Min(22, delta.Length() / 8);
        NPC.velocity = Vector2.Lerp(NPC.velocity, delta.SafeNormalize(Vector2.Zero) * targetSpeed, 0.24f);
    }

    private Vector2 AimAt(Player target) => Phase == Act.Cage
        ? Vector2.Clamp(target.Center, Focus - new Vector2(680, 380), Focus + new Vector2(680, 380))
        : target.Center;

    internal Vector2 DashDirection(Player target) => DashAxis != Vector2.Zero
        ? DashAxis : (AimAt(target) - NPC.Center).SafeNormalize(Vector2.UnitX);

    // A locked pass outlives its target until the server cancels or redirects it.
    internal bool HasAim => Fighting && (DashAxis != Vector2.Zero || NPC.HasValidTarget);
    internal Vector2 CueDirection => DashAxis != Vector2.Zero ? DashAxis :
        NPC.HasValidTarget ? DashDirection(Main.player[NPC.target]) : Vector2.UnitY;

    private void PositionForAttack(TailorPattern pattern, Vector2 aim, float side)
    {
        int t = pattern.Beat;
        bool preparing = pattern.DashFrame < TailorRules.Dash;
        Vector2 offset;
        switch (Phase)
        {
            case Act.Cross:
                // Draw the scissors across the top of the player before reversing through the cuts.
                float arc = Math.Clamp(t / 120f, 0, 1) * MathF.PI;
                offset = preparing
                    ? new Vector2(-side * 440 * MathF.Cos(arc), -215 - 180 * MathF.Sin(arc))
                    : new Vector2(-side * 390, -170);
                break;
            case Act.Cage:
                // Climb from below, drop back on the far side, climb across the first pass.
                if (t >= TailorPattern.Return)
                    side = -side;
                offset = preparing ? new Vector2(-side * 390, 235) : new Vector2(side * 390, -195);
                break;
            default:
                offset = preparing ? new Vector2(-side * 430, -260) : new Vector2(side * 430, -195);
                break;
        }
        bool resting = Phase switch
        {
            Act.Cross => t is >= 280 and < 326,
            Act.Cage => t is >= 292 and < 344,
            _ => t is >= 220 and < 274
        };
        if (resting)
            NPC.velocity = Vector2.Zero;
        else
            Hover(aim + offset, Tick > 0 ? 1.15f : 1);
    }

    private void Dance(Player target)
    {
        TailorPattern pattern = Pattern;
        int t = pattern.DashFrame;
        float side = pattern.Cycle % 2 == 0 ? 1 : -1;
        Vector2 aim = AimAt(target);
        if (t is >= TailorRules.Lock and < TailorRules.Dash)
        {
            NPC.velocity = Vector2.Zero;
            if (t == TailorRules.Lock)
            {
                DashAxis = (aim - NPC.Center).SafeNormalize(Vector2.UnitX);
                if (Authority)
                    NPC.netUpdate = true;
            }
            return;
        }
        if (DashTime > 0)
            return;
        if (t == TailorRules.Dash)
        {
            Vector2 direction = DashDirection(target);
            DashTime = TailorRules.DashTicks;
            NPC.velocity = direction * TailorRules.DashSpeed;
            ApplyPhase();
            if (Authority)
            {
                Vector2 cross = NPC.Center + direction * 450;
                Cut(cross, direction, ThreadKind.Cut);
                Cut(cross, new Vector2(-direction.X, direction.Y), ThreadKind.Cut);
                NPC.netUpdate = true;
            }
            return;
        }
        DashAxis = Vector2.Zero;
        PositionForAttack(pattern, aim, side);
        if (!Authority)
            return;
        if (Phase == Act.Cross && pattern.Beat == 1)
            Cut(aim, new Vector2(side, 0.46f), ThreadKind.Spin);
        if (pattern.VolleyFrame is 112 or 137)
        {
            Vector2 forward = (aim - NPC.Center).SafeNormalize(Vector2.UnitX);
            float distance = Math.Min(target.Distance(NPC.Center), Vector2.Distance(aim, NPC.Center));
            Vector2 tip = NPC.Center + forward * TailorRules.NeedleOffset(distance);
            int fan = pattern.VolleyFrame == 137 ? 0 : Woven ? 3 : 2;
            for (int i = -fan; i <= fan; i++)
                Fire(ThreadKind.Needle, tip, forward.RotatedBy(i * 0.17) * TailorRules.NeedleSpeed);
        }
        if (pattern.VolleyFrame == 150)
            Fire(ThreadKind.Shuttle, NPC.Center, NPC.DirectionTo(aim) * TailorRules.ThrowSpeed);

        int offset = pattern.Beat - pattern.FirstCut;
        if (!AtFloor && offset >= 0 && offset % pattern.Step == 0 && offset / pattern.Step < pattern.Count)
        {
            int n = offset / pattern.Step;
            Vector2 axis = (0.46f + n * 0.13f).ToRotationVector2();
            axis.X *= n % 2 == 0 ? side : -side;
            bool last = n == pattern.Count - 1;
            Cut(aim, axis, last ? ThreadKind.Finisher : ThreadKind.Cut);
            if (Phase == Act.Cage)
                Cut(aim, new Vector2(-axis.X, axis.Y), n == 0 ? ThreadKind.Spin : ThreadKind.Cut);
        }
    }

    private void Cut(Vector2 point, Vector2 axis, ThreadKind kind) => Fire(kind, point, axis, TailorRules.Slash);

    internal void Fire(ThreadKind kind, Vector2 origin, Vector2 velocity, int damage = TailorRules.Flight)
    {
        if (!Authority)
            return;
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity, ModContent.ProjectileType<TailorThread>(),
            damage, 0, Main.myPlayer, (int)kind, NPC.whoAmI, Encounter);
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode != NetmodeID.Server)
            TailorView.DrawBoss(this, spriteBatch, screenPos);
        return false;
    }
}
