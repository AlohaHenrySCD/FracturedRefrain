using System;
using System.IO;
using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Consumables;
using FracturedRefrain.Content.Projectiles.BlankNotebook;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;

internal enum Move
{
    Bombs, Arcs, Ram, Lunge, Spears, Guard, Skulls, Ink, Outline,
    PageTear, WingFan, Claws, Breath, Pencil, Sweep, EchoCat, EchoMask, EchoShaman
}

[AutoloadBossHead]
public sealed class BlankNotebookBoss : ModNPC
{
    private enum Mode { Turning, Fighting, Dying, Abandoned }
    private readonly record struct Beat(Move Move, int Duration);
    private static readonly Beat[][] Score =
    [
        [new(Move.Bombs, 130), new(Move.Arcs, 146), new(Move.Pencil, 100), new(Move.Ram, 166)],
        [new(Move.Lunge, 174), new(Move.Guard, 128), new(Move.Spears, 158)],
        [new(Move.Guard, 128), new(Move.Skulls, 163), new(Move.Lunge, 174), new(Move.Outline, 150),
         new(Move.Spears, 158), new(Move.Ink, 144)],
        [new(Move.Ram, 166), new(Move.Ink, 144), new(Move.Arcs, 146), new(Move.Outline, 150),
         new(Move.Bombs, 130), new(Move.Skulls, 163)],
        [new(Move.PageTear, 214), new(Move.EchoCat, 114), new(Move.WingFan, 144), new(Move.Pencil, 184),
         new(Move.Claws, 214), new(Move.EchoMask, 100), new(Move.PageTear, 214), new(Move.EchoShaman, 163),
         new(Move.Breath, 157), new(Move.Sweep, 162)]
    ];

    private static int nextId;
    internal int EncounterId { get; private set; }
    internal int AttackSeq { get; private set; }
    private Mode State { get => (Mode)NPC.ai[0]; set => NPC.ai[0] = (int)value; }
    private int Page { get => (int)NPC.ai[1]; set => NPC.ai[1] = value; }
    private int Index { get => (int)NPC.ai[2]; set => NPC.ai[2] = value; }
    internal int Tick { get => (int)NPC.ai[3]; private set => NPC.ai[3] = value; }
    internal bool Fighting => State == Mode.Fighting;
    internal Move Current => Score[Page][Index].Move;
    internal bool Bold { get; private set; }
    private bool commitDeath;
    private int lastEffect = -1;
    // The stationary book's bottom is the server-selected anchor, including on late joins.
    // Building and clearing the library are blocked while this NPC is active.
    private static bool Temporary => !GrandLibraryWorldSystem.HasLibrary;
    internal bool CanStrike(Player player) => Common.LibraryBalance.AllowedTarget(Temporary, Present(player));
    internal Rectangle Arena => !Temporary ? GrandLibraryWorldSystem.VaultBounds :
        new Rectangle((int)NPC.Bottom.X / 16 - 82, (int)NPC.Bottom.Y / 16 - 47, 164, 94);
    internal Vector2 Gallery => Temporary ? NPC.Bottom : new(GrandLibraryWorldSystem.VaultBounds.Center.X * 16,
        (GrandLibraryWorldSystem.VaultBounds.Bottom - 47) * 16);

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 5;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = false;
    }

    public override void SetDefaults()
    {
        NPC.width = 364;
        NPC.height = 206;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.hide = NPC.immortal = NPC.dontTakeDamage = true;
        NPC.lifeMax = 40000;
        NPC.defense = 42;
        NPC.knockBackResist = 0;
        NPC.value = Item.buyPrice(gold: 16);
        NPC.aiStyle = -1;
        if (Main.netMode != NetmodeID.Server)
            Music = MusicID.Boss2;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * balance);

    public override bool CanHitPlayer(Player target, ref int cooldownSlot) => false;
    public override bool CheckActive() => false;
    public override void DrawBehind(int index) => Main.instance.DrawCacheNPCsBehindNonSolidTiles.Add(index);

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            EncounterId = ++nextId;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(EncounterId);
        writer.Write(AttackSeq);
        writer.Write(Bold);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        EncounterId = reader.ReadInt32();
        AttackSeq = reader.ReadInt32();
        Bold = reader.ReadBoolean();
        NPC.immortal = NPC.dontTakeDamage = !Fighting;
    }

    internal bool Present(Player player) => player.active && !player.dead && !player.ghost &&
        Arena.Contains(player.Center.ToTileCoordinates());

    private bool TargetPlayer()
    {
        if (NPC.target < Main.maxPlayers && Present(Main.player[NPC.target]))
            return true;
        foreach (Player player in Main.ActivePlayers)
        {
            if (!Present(player))
                continue;
            NPC.target = player.whoAmI;
            NPC.netUpdate = true;
            return true;
        }
        return false;
    }

    private int NextPage => (NPC.life * 100L) switch
    {
        var hp when hp <= NPC.lifeMax * 30L => 4,
        var hp when hp <= NPC.lifeMax * 47L => 3,
        var hp when hp <= NPC.lifeMax * 65L => 2,
        var hp when hp <= NPC.lifeMax * 82L => 1,
        _ => 0
    };

    public override void AI()
    {
        NPC.timeLeft = 750;
        Tick++;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (State == Mode.Dying)
            {
                if (Tick >= 120 && !commitDeath)
                {
                    commitDeath = true;
                    NPC.immortal = false;
                    NPC.life = 0;
                    NPC.checkDead();
                    NPC.netUpdate = true;
                    return;
                }
            }
            else if (!TargetPlayer())
            {
                if (State != Mode.Abandoned)
                    Transition(Mode.Abandoned);
                else if (Tick >= 120)
                {
                    NPC.active = false;
                    NPC.netUpdate = true;
                    if (Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
                }
            }
            else if (State == Mode.Abandoned || NextPage > Page)
            {
                Transition(Mode.Turning);
                Page = NextPage;
            }
            else if (State == Mode.Turning && Tick >= 40)
            {
                if (DrawCast())
                    BeginBeat();
                else
                    Transition(Mode.Turning);
            }
            else if (Fighting && Tick >= Duration)
            {
                bool empower = Current == Move.Outline && Find<SketchXolotlNPC>() is { Interrupted: false };
                Index = (Index + 1) % Score[Page].Length;
                Bold = empower;
                BeginBeat();
            }
        }

        if (Main.netMode != NetmodeID.Server)
            Effects();
    }

    private int Duration
    {
        get
        {
            if (Current == Move.Outline && Find<SketchXolotlNPC>() is { Interrupted: true } shaman)
                return shaman.RecoveryTick;
            int duration = Score[Page][Index].Duration;
            return Bold ? duration * 10 / 13 : duration;
        }
    }

    private void Transition(Mode mode)
    {
        State = mode;
        Tick = Index = 0;
        AttackSeq++;
        Bold = false;
        NPC.immortal = NPC.dontTakeDamage = NPC.netUpdate = true;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is NotebookSketch sketch && sketch.EncounterId == EncounterId)
            {
                n.active = false;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, n.whoAmI);
            }
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.ModProjectile is NotebookShot shot && shot.EncounterId == EncounterId)
                p.Kill();
    }

    private T Find<T>() where T : NotebookSketch
    {
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is T sketch && sketch.EncounterId == EncounterId)
                return sketch;
        return null;
    }

    private bool DrawCast()
    {
        bool Spawn<T>(int x) where T : NotebookSketch
        {
            int i = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X + x, (int)NPC.Center.Y,
                ModContent.NPCType<T>(), ai0: NPC.whoAmI, Target: NPC.target);
            if ((uint)i >= Main.maxNPCs)
                return false;
            ((NotebookSketch)Main.npc[i].ModNPC).Bind(this);
            return true;
        }

        if (Page == 4)
            return Spawn<SketchGlaurungNPC>(0);
        if (Page >= 2 && !Spawn<SketchXolotlNPC>(-165))
            return false;
        return Page is 0 or 3 ? Spawn<SketchGunKatNPC>(165) : Spawn<SketchPapalotlNPC>(165);
    }

    private Vector2 EchoOffset => Current switch
    {
        Move.EchoShaman => new Vector2(-182, 0),
        Move.EchoCat or Move.EchoMask => new Vector2(182, 0),
        _ => Vector2.Zero
    };

    private void BeginBeat()
    {
        State = Mode.Fighting;
        NPC.immortal = NPC.dontTakeDamage = false;
        Tick = 0;
        AttackSeq++;
        NPC.netUpdate = true;
        Player player = Main.player[NPC.target];
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is NotebookSketch sketch && sketch.EncounterId == EncounterId)
                sketch.Begin(this, player);

        Vector2 origin = NPC.Center + EchoOffset, aim = player.Center - origin;
        switch (Current)
        {
            case Move.Pencil:
                for (int i = 0; i < (Page == 4 ? 3 : 1); i++)
                    Fire<GiantPencilStabProj>(player.Center, Vector2.Zero, 48, i * 48, player.whoAmI);
                break;
            case Move.Sweep:
                float y = MathHelper.Clamp(player.Center.Y, Gallery.Y - 355, Gallery.Y + 355);
                Fire<GiantEraserSweepProj>(new Vector2(Gallery.X - 1280, y), Vector2.UnitX, 48);
                break;
            case Move.EchoCat:
                for (int i = -2; i <= 2; i++)
                    Fire<GunKatBombProj>(origin, aim + Vector2.UnitX * (i * 210), 44);
                break;
            case Move.EchoMask:
                Fire<PapalotlCounterStabProj>(origin, aim.SafeNormalize(Vector2.UnitY), 46, parameter: 36);
                break;
            case Move.EchoShaman:
                for (int side = -1; side <= 1; side += 2)
                    Fire<XolotlSkullProj>(origin, new Vector2(side * 6, -4), 36, parameter: player.whoAmI);
                break;
        }
    }

    // Page tears also launch their blades here, with their own base damage.
    internal static int ShotDamage(int raw) => raw > 0 ? raw + Math.Max(1, (raw + 2) / 4) : 0;

    internal void Fire<T>(Vector2 start, Vector2 aim, int damage, int delay = 0, float parameter = 0) where T : NotebookShot
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && Fighting)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), start, aim, ModContent.ProjectileType<T>(),
                ShotDamage(damage), 0, Main.myPlayer, NPC.whoAmI, -delay, parameter);
    }

    public override bool CheckDead()
    {
        if (commitDeath)
            return true;
        NPC.life = 1;
        NPC.dontTakeDamage = true;
        if (Main.netMode != NetmodeID.MultiplayerClient && State != Mode.Dying)
            Transition(Mode.Dying);
        return false;
    }

    public override void OnKill() => GrandLibraryWorldSystem.MarkNotebookDowned();
    public override void BossLoot(ref int potionType) => potionType = ItemID.GreaterHealingPotion;
    public override void ModifyNPCLoot(NPCLoot loot) =>
        Common.Hardmode.WorkshopLoot.Personal<LibraryPaperBundle>(loot);

    private void Effects()
    {
        if (lastEffect != AttackSeq)
        {
            lastEffect = AttackSeq;
            if (!Fighting)
                SoundEngine.PlaySound(SoundID.Item1, NPC.Center);
            else if (Current == Move.Breath)
                SoundEngine.PlaySound(SoundID.Roar with { Volume = .6f }, NPC.Center);
            else if (Current is Move.Guard or Move.Outline or Move.Pencil or Move.Sweep)
                SoundEngine.PlaySound(SoundID.Item4, NPC.Center);
        }
        if (State is Mode.Turning or Mode.Dying && Tick % 2 == 0)
        {
            Dust scrap = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.Confetti_Yellow, 1, -2);
            scrap.noLight = true;
            scrap.color = Pencil.Paper;
        }
    }

    private void DrawBoundary(SpriteBatch batch, Vector2 screenPos)
    {
        Rectangle bounds = Arena;
        Vector2 corner = bounds.TopLeft() * 16 - screenPos;
        int width = bounds.Width * 16, height = bounds.Height * 16;
        Rectangle pixel = new Rectangle(0, 0, 1, 1);
        void Dash(int x, int y, int w, int h)
        {
            Rectangle mark = new((int)corner.X + x, (int)corner.Y + y, w, h);
            Rectangle edge = mark;
            edge.Inflate(2, 2);
            batch.Draw(TextureAssets.MagicPixel.Value, edge, pixel, Pencil.Lead);
            batch.Draw(TextureAssets.MagicPixel.Value, mark, pixel, Pencil.Paper);
        }
        for (int x = 0; x < width; x += 32)
        {
            Dash(x, -2, 20, 4);
            Dash(x, height - 2, 20, 4);
        }
        for (int y = 0; y < height; y += 32)
        {
            Dash(-2, y, 4, 20);
            Dash(width - 2, y, 4, 20);
        }
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Temporary)
            DrawBoundary(batch, screenPos);
        Texture2D art = TextureAssets.Npc[Type].Value;
        int frame = State == Mode.Turning ? Math.Min(3, Tick / 10) :
            State == Mode.Dying ? Math.Clamp((Tick - 76) / 9, 0, 4) : 0;
        Vector2 center = NPC.Center + Vector2.UnitY * (5 * MathF.Sin((float)Main.GameUpdateCount * .04f));
        Rectangle src = art.Frame(1, 5, 0, frame);
        Vector2 scale = new(Page == 4 && Fighting ? 1.42f : 1, 1);
        batch.Draw(art, center - screenPos, src, Color.White, 0, src.Size() * .5f, scale, SpriteEffects.None, 0);
        if (Page == 4 && (Fighting || State == Mode.Turning && Tick > 20))
        {
            Span<Vector2> seam = stackalloc Vector2[13];
            for (int i = 0; i < seam.Length; i++)
                seam[i] = center + new Vector2((i % 2 == 0 ? -1 : 1) * (5 + i % 4), (i - 6) * 16);
            Pencil.SketchPolyline(seam, Fighting ? 1 : Pencil.SmoothStep((Tick - 20) / 20f), 1, Pencil.Lead, 14);
            if (Fighting && Tick < 58)
            {
                int echo = Current switch
                {
                    Move.EchoCat => ModContent.NPCType<SketchGunKatNPC>(),
                    Move.EchoMask => ModContent.NPCType<SketchPapalotlNPC>(),
                    Move.EchoShaman => ModContent.NPCType<SketchXolotlNPC>(),
                    _ => -1
                };
                if (echo >= 0)
                {
                    Main.instance.LoadNPC(echo);
                    Texture2D image = TextureAssets.Npc[echo].Value;
                    Rectangle sheet = image.Frame(1, 3, 0, Tick / 5 % 3);
                    float draw = Pencil.Unit(Tick / 22f);
                    Vector2 page = center + EchoOffset;
                    Pencil.SketchScribbleFill(page, 100, draw, 1 - draw, Pencil.Lead);
                    batch.Draw(image, page - screenPos, sheet,
                        Color.White * (Pencil.SmoothStep(draw) * Pencil.SmoothStep((58 - Tick) / 18f)),
                        0, sheet.Size() * .5f, .5f + .5f * Pencil.EaseOutBack(draw), SpriteEffects.None, 0);
                }
            }
        }
        if (State == Mode.Dying && Tick < 86)
        {
            float x = Math.Min(392, Tick * 5);
            Pencil.Line(center + new Vector2(-196, 0), center + new Vector2(x - 196, 0), Pencil.Paper, 196);
            int type = ModContent.ProjectileType<GiantEraserSweepProj>();
            Main.instance.LoadProjectile(type);
            Texture2D rubber = TextureAssets.Projectile[type].Value;
            batch.Draw(rubber, center + new Vector2(x - 196, 0) - screenPos, null, Color.White,
                .18f, rubber.Size() / 2, 1.2f, SpriteEffects.None, 0);
        }
        return false;
    }
}
