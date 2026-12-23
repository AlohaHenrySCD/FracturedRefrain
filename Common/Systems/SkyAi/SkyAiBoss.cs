using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi;

public abstract class SkyAiBoss : ModNPC
{
    public abstract SkyAiKind Kind { get; }
    protected abstract int BaseLife { get; }
    protected abstract int DropItemType { get; }
    protected abstract int BaseDefense { get; }
    protected abstract Point BossHitbox { get; }
    protected abstract void RunAttack(SkyAiSession session);
    protected virtual bool CanReceiveHit(SkyAiSession session) => true;
    protected virtual void AdjustHit(ref NPC.HitModifiers modifiers) { }
    protected virtual void OnLifeChanged(SkyAiSession session) { }
    protected virtual bool CanFinish(SkyAiSession session) => true;
    internal virtual void OnAttackStart() { }
    protected virtual void OnEncounterStart(SkyAiSession session) { }
    protected virtual void OnEncounterEnd(SkyAiSession session, bool victory) { }
    protected virtual void DrawBossBehind(SpriteBatch batch, Vector2 screenPos, Color drawColor) { }
    protected virtual void DrawBossExtra(SpriteBatch batch, Vector2 screenPos, Color drawColor) { }
    protected virtual void WriteExtraBossAI(BinaryWriter writer) { }
    protected virtual void ReadExtraBossAI(BinaryReader reader) { }
    protected virtual bool AcceptItem(Player player, Item item) => true;
    protected virtual bool AcceptProjectile(Projectile projectile) => true;
    public SkyAiSession Session { get; private set; }
    protected int Mode => (int)NPC.ai[0];
    private int previousLife;

    protected virtual void SetBossStaticDefaults() { }

    public sealed override void SetStaticDefaults()
    {
        SkyAiWorldSystem.Register(Kind, Type);
        Main.npcFrameCount[Type] = 8;
        // Telegraphs can reach the screen while the boss is outside the vanilla draw margin.
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        SetBossStaticDefaults();
    }

    public sealed override void SetDefaults()
    {
        NPC.width = BossHitbox.X;
        NPC.height = BossHitbox.Y;
        NPC.lifeMax = BaseLife;
        NPC.defense = BaseDefense;
        NPC.damage = 0;
        NPC.value = 0;
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
        NPC.friendly = NPC.dontTakeDamage = true;
        NPC.townNPC = NPC.boss = false;
    }

    public sealed override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // ScaleStats_ApplyGameMode already applied the difficulty (including local FTW).
        int scaled = Main.GameMode == GameModeID.Master && !Main.getGoodWorld && SkyAiWorldSystem.SkyAiGoodWorld
            ? BaseLife * 4 : NPC.lifeMax;
        NPC.lifeMax = (int)MathF.Round(scaled * balance);
        NPC.defense = BaseDefense;
    }

    public sealed override void OnSpawn(IEntitySource source) => ApplyMode();
    public sealed override bool CheckActive() => false;
    public sealed override bool CanChat() => SkyAiWorldSystem.IsSiteOpen(Kind) && Mode is 0 or 1;
    public sealed override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public sealed override bool CanBeHitByNPC(NPC attacker) => false;

    public sealed override void BossHeadSlot(ref int index)
    {
        if (Mode != 2 || Main.netMode != NetmodeID.Server && !SkyAiWorldSystem.Admitted(Main.LocalPlayer, Kind))
            index = -1;
    }

    protected string Dialogue(string key, params object[] args) =>
        Language.GetTextValue($"Mods.FracturedRefrain.NPCs.{Name}.Dialogue.{key}", args);
    protected virtual string AfterChat() => Dialogue("After");
    public sealed override string GetChat() => SkyAiWorldSystem.IsDowned(Kind) ? AfterChat() : Dialogue("Before");

    public sealed override void SetChatButtons(ref string button, ref string button2)
    {
        button = Dialogue(SkyAiWorldSystem.IsDowned(Kind) ? "Rematch" : "Challenge");
        button2 = Language.GetTextValue("Mods.FracturedRefrain.Common.SkyAi.RulesButton");
    }

    public sealed override void OnChatButtonClicked(bool firstButton, ref string shopName)
    {
        if (!firstButton)
        {
            Main.npcChatText = Dialogue("Rules");
            return;
        }
        if (SkyAiEncounterSystem.TryChallenge(Main.LocalPlayer, Kind, 0, Session?.Id ?? 0))
        {
            Main.LocalPlayer.SetTalkNPC(-1);
            Main.npcChatText = "";
        }
    }

    private void ApplyMode()
    {
        NPC.friendly = Mode != 2;
        NPC.boss = Mode == 2;
        NPC.dontTakeDamage = Mode != 2 || Session == null || Session.Locked || !CanReceiveHit(Session);
        NPC.damage = 0;
    }

    internal void Begin(SkyAiSession s)
    {
        Session = s;
        previousLife = NPC.life;
        OnEncounterStart(s);
        ApplyMode();
        s.Sync();
    }

    internal void StartCombat(SkyAiSession s)
    {
        NPC.ai[0] = 2;
        NPC.Center = s.At(0, -16);
        NPC.velocity = Vector2.Zero;
        s.NextAttack(0);
        ApplyMode();
    }

    internal void End(SkyAiSession s, bool victory) => OnEncounterEnd(s, victory);

    public sealed override void AI()
    {
        if (!SkyAiWorldSystem.IsSiteOpen(Kind))
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                SkyAiWorldSystem.Remove(NPC);
            return;
        }
        if (Mode is 0 or 1)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient && Session is { Recruiting: true })
                Session.Tick++;
            NPC.velocity = Vector2.Zero;
            if (SkyAiWorldSystem.TryGetCenter(Kind, out Point c))
                NPC.Center = SkyAiLayout.World(c, -5, 37);
        }
        else if (Session is { Valid: true, Fighting: true } s)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                s.Tick++;
            else
            {
                CheckLife();
                if (!s.Valid)
                    return;
                int before = s.AttackSeq;
                RunAttack(s);
                if (s.Valid && before == s.AttackSeq)
                    s.Tick++;
            }
        }
        ApplyMode();
    }

    protected Vector2 TravelStep(Vector2 destination, float limit)
    {
        Vector2 delta = destination - NPC.Center;
        return delta.LengthSquared() > limit * limit ? Vector2.Normalize(delta) * limit : delta;
    }

    protected void MoveTo(Vector2 destination, float speed)
    {
        Vector2 next = TravelStep(destination, speed);
        // Clients coast between snapshots. Send the shortened last step and the first stop.
        if (next != NPC.velocity && (Vector2.DistanceSquared(destination, NPC.Center) <= speed * speed ||
            Vector2.DistanceSquared(next, NPC.velocity) > 1f))
            NPC.netUpdate = true;
        NPC.velocity = next;
    }

    private void CheckLife()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Session is not { Valid: true, Fighting: true } s ||
            previousLife == NPC.life)
            return;
        previousLife = NPC.life;
        if (Kind != SkyAiKind.ChatGPT && NPC.life * 2 <= NPC.lifeMax)
            s.PhasePending = true;
        OnLifeChanged(s);
        previousLife = NPC.life;
        ApplyMode();
        s.Sync();
    }

    internal bool Allows(int i) => Session is { Valid: true, Fighting: true, Locked: false } s &&
        !NPC.dontTakeDamage && SkyAiEncounterSystem.IsMember(i, Kind, s.Id) &&
        s.Inside(Main.player[i].Center) && CanReceiveHit(s);

    public sealed override bool? CanBeHitByItem(Player player, Item item) =>
        Allows(player.whoAmI) && AcceptItem(player, item) ? null : false;

    public sealed override bool? CanBeHitByProjectile(Projectile projectile) =>
        projectile.friendly && !projectile.hostile && Allows(projectile.owner) && AcceptProjectile(projectile) ? null : false;

    public sealed override void ModifyIncomingHit(ref NPC.HitModifiers modifiers) => AdjustHit(ref modifiers);
    public sealed override void HitEffect(NPC.HitInfo hit) => CheckLife();

    internal bool MayFinish(SkyAiSession s)
    {
        if (!s.Valid || !s.Fighting || NPC.life > 0 || s.WaitingForAck || !CanFinish(s))
            return false;
        foreach (Player p in s.Members)
            if (SkyAiEncounterSystem.IsMember(p.whoAmI, Kind, s.Id))
                return true;
        return false;
    }

    public sealed override bool CheckDead()
    {
        CheckLife();
        if (Main.netMode != NetmodeID.MultiplayerClient && Session != null && MayFinish(Session))
            return true;
        NPC.life = Math.Max(1, NPC.life);
        Session?.Sync();
        return false;
    }

    // Bestiary only. PreKill suppresses the vanilla loot pipeline, including coins, hearts and potions.
    public sealed override void ModifyNPCLoot(NPCLoot loot) => loot.Add(ItemDropRule.Common(DropItemType));

    public sealed override bool PreKill()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && SkyAiEncounterSystem.Finish(Session, true))
            Item.NewItem(NPC.GetSource_Loot(), NPC.Hitbox, DropItemType);
        return false;
    }

    public sealed override void SendExtraAI(BinaryWriter writer)
    {
        SkyAiSession s = Session;
        writer.Write(s?.Id ?? 0);
        writer.Write((byte)Kind);
        writer.Write(s?.Stage ?? (byte)0);
        writer.Write(NPC.lifeMax);
        writer.Write(NPC.life);
        writer.Write(s?.AttackSeq ?? 0);
        writer.WriteVector2(s?.Aim ?? Vector2.Zero);
        writer.Write(s?.Pattern ?? (byte)0);
        writer.Write((byte)((s?.SecondPhase == true ? 1 : 0) | (s?.Locked == true ? 2 : 0) | (s?.WaitingForAck == true ? 4 : 0)));
        writer.Write(s?.Bits ?? new byte[32]);
        WriteExtraBossAI(writer);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        int id = reader.ReadInt32();
        SkyAiKind k = (SkyAiKind)reader.ReadByte();
        byte stage = reader.ReadByte();
        int maximum = reader.ReadInt32(), life = reader.ReadInt32(), seq = reader.ReadInt32();
        Vector2 aim = reader.ReadVector2();
        byte pattern = reader.ReadByte(), flags = reader.ReadByte();
        byte[] members = reader.ReadBytes(32);
        ReadExtraBossAI(reader);
        if (Main.netMode != NetmodeID.MultiplayerClient || k != Kind || members.Length != 32 ||
            id < 0 || maximum <= 0 || life < 0 || life > maximum || seq < 0 || flags > 7 ||
            !float.IsFinite(aim.X) || !float.IsFinite(aim.Y))
            return;
        NPC.lifeMax = maximum;
        NPC.life = life;
        Session = SkyAiEncounterSystem.Snapshot(this, id);
        if (Session != null)
        {
            Session.Stage = stage;
            Session.AttackSeq = seq;
            Session.Aim = aim;
            Session.Pattern = pattern;
            Session.SecondPhase = (flags & 1) != 0;
            Session.Locked = (flags & 2) != 0;
            Session.WaitingForAck = (flags & 4) != 0;
            members.CopyTo(Session.Bits, 0);
        }
        ApplyMode();
    }

    protected virtual int AttackFrame(SkyAiSession s) => s.Attack == 2 ? 6 : s.Tick % 30 < 18 ? 4 : 5;

    public sealed override void FindFrame(int frameHeight)
    {
        int t = (int)(NPC.frameCounter++ % 58);
        int frame = Mode switch
        {
            3 => 7,
            2 when Session != null => AttackFrame(Session),
            1 => 3,
            _ when Main.netMode != NetmodeID.Server && Main.LocalPlayer.talkNPC == NPC.whoAmI => 3,
            _ => t < 18 ? 0 : t < 36 ? 1 : t < 54 ? 0 : 2
        };
        NPC.frame.Y = frameHeight * Math.Clamp(frame, 0, 7);
    }

    public sealed override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || !SkyAiWorldSystem.Admitted(Main.LocalPlayer, Kind))
            return false;
        Texture2D body = TextureAssets.Npc[Type].Value;
        Texture2D glow = ModContent.Request<Texture2D>(Texture + "_Glow").Value;
        SpriteEffects flip = NPC.spriteDirection > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Rectangle frame = new(0, NPC.frame.Y, body.Width, body.Height / 8);
        Vector2 pos = NPC.Center - screenPos;
        Vector2 origin = frame.Size() / 2;
        DrawBossBehind(spriteBatch, screenPos, drawColor);
        spriteBatch.Draw(body, pos, frame, NPC.GetAlpha(drawColor), NPC.rotation, origin, NPC.scale, flip, 0);
        spriteBatch.Draw(glow, pos, frame, NPC.GetAlpha(Color.White), NPC.rotation, origin, NPC.scale, flip, 0);
        DrawBossExtra(spriteBatch, screenPos, drawColor);
        return false;
    }
}
