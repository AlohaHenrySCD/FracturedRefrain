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
    protected virtual int Contact => 75;
    protected virtual bool Charging => false;
    protected virtual bool Left => false;
    protected virtual float Rotation => 0;
    protected bool Empowered => !Left && Book is { Bold: true };
    protected int Time => Book?.Tick ?? 0;
    protected int Clock => Empowered ? Time * 13 / 10 : Time;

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
        NPC.realLife = book.NPC.whoAmI;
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
        NPC.realLife = (int)NPC.ai[0];
    }

    public override bool CheckActive() => false;
    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;
    public override bool CanHitPlayer(Player target, ref int cooldownSlot) =>
        Book is { } book && book.AttackSeq == Sequence && Charging && BlankNotebookBoss.Present(target);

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
        NPC.dontTakeDamage = false;
        NPC.realLife = book.NPC.whoAmI;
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
        NPC.Center = Vector2.Lerp(NPC.Center, rest, .065f);
        NPC.spriteDirection = player.Center.X < NPC.Center.X ? -1 : 1;
    }

    protected virtual void Details(BlankNotebookBoss book) { }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || Book is not { } book)
            return false;
        Details(book);
        Texture2D art = TextureAssets.Npc[Type].Value;
        Rectangle frame = art.Frame(1, 3, 0, (int)(Main.GameUpdateCount / 5 % 3));
        SpriteEffects flip = NPC.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        void Layer(Vector2 offset, Color tint) => batch.Draw(art, NPC.Center + offset - screenPos, frame,
            tint, Rotation, frame.Size() / 2, 1, flip, 0);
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
    protected override bool Charging => Dashing && Local >= Warning && Local < Interval - 4;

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
        NPC.Center = Vector2.Lerp(From, To, MathHelper.Clamp((Local - Warning) / (float)(Interval - Warning - 4), 0, 1));
    }

    protected override void Details(BlankNotebookBoss book)
    {
        if (!Dashing || Clock >= Count * Interval)
            return;
        if (Local < Warning)
        {
            Vector2 rail = (To - From).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * 54;
            Pencil.Dash(From - rail, To - rail);
            Pencil.Dash(From + rail, To + rail);
            Pencil.Dash(From, To);
            Pencil.Ring(To, 35, Pencil.Draft, dotted: true);
        }
        else if (Charging)
            Pencil.Stroke(From, NPC.Center, 7);
    }
}
