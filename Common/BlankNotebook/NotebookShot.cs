using System.IO;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.NPCs.Bosses.BlankNotebook;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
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
    public override bool? CanDamage() => Live && Book != null ? null : false;
    public override bool CanHitPlayer(Player target) => GrandLibraryWorldSystem.VaultBounds.Contains(target.Center.ToTileCoordinates());

    public sealed override void AI()
    {
        if (++Projectile.ai[1] >= Lifetime || Book == null && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.Kill();
            return;
        }
        if (Age >= 0 && Book != null)
            Step();
    }

    protected virtual void Step() { }
    protected abstract void Draw();

    public sealed override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && Age >= 0 && Book != null)
            Draw();
        return false;
    }

    protected void Sprite(float rotation = 0, float scale = 1, float opacity = 1) =>
        Main.EntitySpriteDraw(Art, Projectile.Center - Main.screenPosition, null, Color.White * opacity,
            rotation, Art.Size() / 2, scale, SpriteEffects.None);
}
