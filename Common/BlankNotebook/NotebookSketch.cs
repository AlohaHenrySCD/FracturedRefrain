using System;
using System.IO;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.BlankNotebook;

public abstract class NotebookSketch : ModNPC
{
    internal int EncounterId { get; private set; }
    protected int Sequence { get; private set; }
    protected Vector2 From;
    protected Vector2 To;
    protected BlankNotebookBoss Book => (uint)NPC.ai[0] < Main.maxNPCs &&
        Main.npc[(int)NPC.ai[0]] is { active: true, ModNPC: BlankNotebookBoss book } &&
        book.EncounterId == EncounterId && book.Fighting ? book : null;
    protected const float CombatSpeed = 1.15f;
    private int spawnAge;
    protected float DrawIn => Pencil.Unit(spawnAge / 22f);
    protected float Pop => Pencil.EaseOutBack(DrawIn);
    protected virtual Vector2 Pose => Vector2.One;
    protected virtual int Contact => 75;
    protected virtual bool Charging => false;
    protected virtual bool Left => false;
    protected virtual float Rotation => 0;
    protected bool Empowered => !Left && Book is { Bold: true };
    protected int Time => Book?.Tick ?? 0;
    protected float AttackTime => Empowered ? Time * 13 / 10f : Time;
    protected int Clock => (int)AttackTime;

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 3;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 110;
        NPC.height = 106;
        NPC.noGravity = NPC.noTileCollide = NPC.netAlways = NPC.lavaImmune = true;
        NPC.dontCountMe = true;
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.lifeMax = 40000;
        NPC.defense = 38;
        NPC.damage = Contact;
    }

    internal void Bind(BlankNotebookBoss book)
    {
        NPC.realLife = (uint)book.NPC.whoAmI < Main.maxNPCs ? book.NPC.whoAmI : -1;
        EncounterId = book.EncounterId;
        NPC.lifeMax = book.NPC.lifeMax;
        NPC.life = book.NPC.life;
        NPC.netUpdate = true;
    }

    internal void Begin(BlankNotebookBoss book, Player player)
    {
        Sequence = book.AttackSeq;
        From = To = NPC.Center;
        NPC.ai[1] = NPC.ai[2] = NPC.ai[3] = 0;
        NPC.netUpdate = true;
        Attack(book, player);
    }

    protected abstract void Attack(BlankNotebookBoss book, Player player);
    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(EncounterId);
        writer.Write(Sequence);
        writer.WriteVector2(From);
        writer.WriteVector2(To);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        EncounterId = reader.ReadInt32();
        Sequence = reader.ReadInt32();
        From = reader.ReadVector2();
        To = reader.ReadVector2();
        NPC.realLife = NPC.ai[0] >= 0 && NPC.ai[0] < Main.maxNPCs ? (int)NPC.ai[0] : -1;
    }

    public override bool CheckActive() => false;
    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        Book is { } book && book.AttackSeq == Sequence && Charging && book.CanStrike(target);

    public sealed override void AI()
    {
        BlankNotebookBoss book = Book;
        if (book == null)
        {
            NPC.dontTakeDamage = true;
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.active = false;
                NPC.netUpdate = true;
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
            }
            return;
        }
        if (Main.netMode != NetmodeID.Server && spawnAge < 22)
            spawnAge = spawnAge == 0 && book.Tick >= 22 ? 22 : spawnAge + 1;
        NPC.dontTakeDamage = false;
        NPC.realLife = (uint)book.NPC.whoAmI < Main.maxNPCs ? book.NPC.whoAmI : -1;
        NPC.life = book.NPC.life;
        NPC.lifeMax = book.NPC.lifeMax;
        NPC.target = book.NPC.target;
        NPC.timeLeft = 750;
        if (Sequence == book.AttackSeq && NPC.target < Main.maxPlayers)
            MoveSketch(book, Main.player[NPC.target]);
    }

    protected virtual void MoveSketch(BlankNotebookBoss book, Player player)
    {
        Vector2 rest = book.NPC.Center + new Vector2(Left ? -290 : 290, 60 * MathF.Sin(Time * .045f));
        NPC.Center = Vector2.Lerp(NPC.Center, rest, .065f * CombatSpeed);
        NPC.spriteDirection = player.Center.X < NPC.Center.X ? -1 : 1;
    }

    protected virtual void Details(BlankNotebookBoss book) { }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || Book is not { } book)
            return false;
        if (Sequence == book.AttackSeq)
            Details(book);
        Texture2D art = TextureAssets.Npc[Type].Value;
        Rectangle frame = art.Frame(1, 3, 0, (int)(Main.GameUpdateCount / 5 % 3));
        SpriteEffects flip = NPC.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 scale = Pose * new Vector2(.55f + .45f * Pop, .1f + .9f * Pop);
        Vector2 center = NPC.Center + Vector2.UnitY * (frame.Height * .45f * (1 - Pop));
        void Layer(Vector2 offset, Color tint) => batch.Draw(art, center + offset - screenPos, frame,
            tint * Pencil.SmoothStep(DrawIn), Rotation, frame.Size() / 2, scale, flip, 0);
        if (DrawIn < 1)
        {
            Vector2 edge = Vector2.UnitX * (frame.Width * .5f);
            Vector2 foot = NPC.Center + Vector2.UnitY * (frame.Height * .42f);
            Pencil.SketchLine(foot - edge, foot + edge, Pop, 1 - DrawIn, Pencil.Paper, 6);
            Pencil.SketchScribbleFill(NPC.Center, frame.Height * .54f, Pop, 1 - DrawIn, Pencil.Lead);
            Pencil.SketchScribbleFill(NPC.Center, frame.Height * .54f, DrawIn, 1 - DrawIn, Pencil.Paper, true);
            Layer(new Vector2(-9, 4) * (1 - DrawIn), Pencil.Paper);
            Layer(new Vector2(7, -3) * (1 - DrawIn), Pencil.Lead);
        }
        if (Empowered)
            for (int i = 0; i < 8; i++)
                Layer((MathHelper.PiOver4 * i).ToRotationVector2() * 5, Pencil.Lead);
        Layer(Vector2.Zero, Empowered ? new Color(193, 186, 178) : Color.White);
        if (this is SketchPapalotlNPC && (Time < 4 || Charging && Clock % 52 < 34))
            Layer(Vector2.Zero, new Color(140, 136, 128, 0));
        return false;
    }
}

// Only the book starts a series. Subsequent rails lock once, on the authority.
public abstract class ChargingSketch : NotebookSketch
{
    protected abstract bool Dashing { get; }
    protected abstract int Interval { get; }
    protected abstract int Warning { get; }
    protected abstract int Count { get; }
    private int Part => (int)NPC.ai[1];
    private int Local => Clock - Part * Interval;
    // Preserve the locked line and beat. Fractional time keeps bold lunges from skipping two steps at once.
    private float Progress => (AttackTime - Part * Interval - Warning)
        * CombatSpeed / (Interval - Warning - 4);
    protected override bool Charging => Dashing && Local >= Warning && Progress < 1;

    protected void Lock(Player player, int part)
    {
        NPC.ai[1] = part;
        From = NPC.Center;
        Vector2 delta = player.Center - From;
        To = From + delta.SafeNormalize(Vector2.UnitX) * Math.Min(1450, delta.Length() + 285);
        NPC.netUpdate = true;
    }

    protected override void MoveSketch(BlankNotebookBoss book, Player player)
    {
        if (!Dashing || Clock >= Count * Interval)
        {
            base.MoveSketch(book, player);
            return;
        }
        if (Main.netMode != NetmodeID.MultiplayerClient && Clock / Interval > Part)
            Lock(player, Clock / Interval);
        NPC.spriteDirection = To.X < From.X ? -1 : 1;
        NPC.Center = Vector2.Lerp(From, To, MathHelper.Clamp(Progress, 0, 1));
    }

    protected override void Details(BlankNotebookBoss book)
    {
        if (!Dashing || Clock >= Count * Interval)
            return;
        Vector2 axis = (To - From).SafeNormalize(Vector2.UnitX);
        Vector2 normal = new(-axis.Y, axis.X);
        if (Local < Warning)
        {
            float draw = Pencil.EaseInOutSine(Local / (Warning - 6f));
            float heat = Pencil.SmoothStep(1 - (Warning - Local) / 10f);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 offset = normal * (54 * i);
                Pencil.SketchDash(From + offset, To + offset, draw, 1, Pencil.Draft, 3, heat);
            }
            Pencil.Arrow(To, axis, Pencil.SmoothStep((Local - Warning + 12) / 8f), 1, Pencil.Red);
            return;
        }
        float opacity = Pencil.SmoothStep((Interval - Local) / 10f);
        for (int i = -2; i <= 2; i++)
        {
            Vector2 end = NPC.Center + normal * (i * 19 + Pencil.Jitter(i) * 5);
            float length = Math.Min(Vector2.Distance(From, NPC.Center), 235 + 60 * Pencil.Jitter(i + 7));
            for (int j = 0; j < 4; j++)
                Pencil.SketchLine(end - axis * (length * j / 4), end - axis * (length * (j + 1) / 4),
                    1, opacity * (4 - j) * .18f, Pencil.Lead, 6 - j);
        }
    }
}
