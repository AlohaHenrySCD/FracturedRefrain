using System;
using System.IO;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.BlankNotebook;

public abstract class NotebookShot : ModProjectile
{
    internal int EncounterId { get; private set; }
    private int attackSeq;
    protected Vector2 Start;
    protected Vector2 Aim;
    protected int Age => (int)Projectile.ai[1];
    protected ref float Parameter => ref Projectile.ai[2];
    protected abstract int Lifetime { get; }
    protected virtual int Windup => 32;
    protected virtual int Size => 24;
    protected bool Live => Age >= Windup && Age < Lifetime;
    protected float Emergence => Pencil.EaseOutCubic(Age / 12f);
    protected float FadeOut => Pencil.SmoothStep((Lifetime - Age) / 10f);
    protected float Guide => Pencil.EaseInOutSine(Age / (Windup - 7f));
    protected float Heat => Pencil.SmoothStep(1 - (Windup - Age) / 10f);
    protected Vector2 Boil => new(Pencil.Jitter(Projectile.identity), Pencil.Jitter(Projectile.identity + 73));
    private readonly Vector2[] history = new Vector2[6];
    private int samples;
    protected Texture2D Art => TextureAssets.Projectile[Type].Value;

    protected BlankNotebookBoss Book => (uint)Projectile.ai[0] < Main.maxNPCs &&
        Main.npc[(int)Projectile.ai[0]] is { active: true, ModNPC: BlankNotebookBoss book } &&
        book.EncounterId == EncounterId && book.AttackSeq == attackSeq && book.Fighting ? book : null;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = Size;
        Projectile.aiStyle = -1;
        Projectile.hostile = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
    }

    // NewProjectile immediately broadcasts after OnSpawn. Capture the entire plan here.
    public override void OnSpawn(IEntitySource source)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if ((uint)Projectile.ai[0] >= Main.maxNPCs || Main.npc[(int)Projectile.ai[0]].ModNPC is not BlankNotebookBoss book)
            return;
        EncounterId = book.EncounterId;
        attackSeq = book.AttackSeq;
        Start = Projectile.Center;
        Aim = Projectile.velocity;
        Projectile.velocity = Vector2.Zero;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(EncounterId);
        writer.Write(attackSeq);
        writer.WriteVector2(Start);
        writer.WriteVector2(Aim);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        EncounterId = reader.ReadInt32();
        attackSeq = reader.ReadInt32();
        Start = reader.ReadVector2();
        Aim = reader.ReadVector2();
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Live && Age < Lifetime - 10 && Book != null ? null : false;
    public override bool CanHitPlayer(Player target) => GrandLibraryWorldSystem.VaultBounds.Contains(target.Center.ToTileCoordinates());

    public sealed override void AI()
    {
        if (++Projectile.ai[1] >= Lifetime || Book == null && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.Kill();
            return;
        }
        if (Age < 0 || Book == null)
            return;
        Step();
        if (Main.netMode != NetmodeID.Server)
        {
            if (samples > 0 && Vector2.DistanceSquared(history[0], Projectile.Center) > 16 && Age % 4 == 0)
                Scraps(Projectile.Center, 1, 1.5f);
            samples = Math.Min(history.Length, samples + 1);
            for (int i = samples - 1; i > 0; i--)
                history[i] = history[i - 1];
            history[0] = Projectile.Center;
        }
    }

    protected virtual void Step() { }
    protected abstract void Draw();

    public sealed override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && Age >= 0 && Book != null)
            Draw();
        return false;
    }

    protected static void Scraps(Vector2 at, int count, float speed, bool shake = false)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        if (shake)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, Vector2.UnitY, 5, 7, 10, 1600, "Notebook"));
        for (int i = 0; i < count; i++)
        {
            bool paper = i % 3 == 1;
            Vector2 velocity = Main.rand.NextVector2Circular(speed, speed) - Vector2.UnitY * (speed * .35f);
            Dust scrap = Dust.NewDustPerfect(at, paper ? DustID.Confetti_Yellow : DustID.Smoke,
                velocity, 40, paper ? Pencil.Paper : Pencil.Lead, paper ? 1.1f : .82f);
            scrap.noLight = true;
        }
    }

    protected void DrawSketchSprite(float rotation = 0, float scale = 1, float opacity = 1,
        bool trail = false, float spin = 0, Vector2? position = null)
    {
        float t = Pencil.Unit(Age / 12f);
        float alpha = Emergence * FadeOut * opacity;
        if (alpha <= 0)
            return;
        float size = scale * (.58f + .42f * Pencil.EaseOutBack(t));
        Vector2 center = (position ?? Projectile.Center) + Boil * 1.25f;
        rotation += Boil.X * .017f;
        void Layer(Vector2 at, float angle, Color color) =>
            Main.EntitySpriteDraw(Art, at - Main.screenPosition, null, color * alpha,
                angle, Art.Size() * .5f, size, SpriteEffects.None);
        if (trail)
            for (int i = samples - 1; i > 0; i -= 2)
                Layer(history[i], rotation - spin * i, Pencil.Lead * ((6 - i) * .061f));
        if (t < 1)
        {
            float radius = Math.Min(80, Math.Max(Art.Width, Art.Height) * scale * .52f);
            Vector2 spread = new Vector2(7, -3) * (1 - t);
            Layer(center - spread, rotation, Pencil.Paper * (1 - t));
            Layer(center + spread, rotation, Pencil.Lead * (1 - t));
            Pencil.SketchScribbleFill(center, radius * (1.3f - .3f * t), t, 1 - t, Pencil.Lead);
            Pencil.SketchScribbleFill(center, radius, t, 1 - t, Pencil.Paper, true);
        }
        Layer(center, rotation, Color.White);
    }
}
