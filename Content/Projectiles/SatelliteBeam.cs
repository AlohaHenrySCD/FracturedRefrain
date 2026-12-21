using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public abstract class SatelliteBeam : ModProjectile
{
    protected const int Reach = 4096;
    protected abstract int Width { get; }
    protected abstract Vector2 Start { get; }
    protected Vector2 EndPoint => Projectile.Center + Projectile.velocity * Reach;
    protected abstract bool Eligible(Player player);
    private readonly byte[] hits = new byte[(Main.maxPlayers + 7) / 8];
    protected int Age => (int)Projectile.ai[2];

    private bool pendingHit;
    private bool confirmedThisTick;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = Reach;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
    }

    // Native position and velocity sync the lock point and unit direction.
    public override bool ShouldUpdatePosition() => false;

    public override void SendExtraAI(BinaryWriter writer) => writer.Write(hits);

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        bool previous = Hit(Main.myPlayer);
        reader.BaseStream.ReadExactly(hits);
        pendingHit |= !previous && Hit(Main.myPlayer);
    }

    protected void CheckHits(bool firing)
    {
        confirmedThisTick = pendingHit;
        pendingHit = false;
        if (!firing || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        foreach (Player player in Main.ActivePlayers)
        {
            int id = player.whoAmI;
            if (player.dead || player.ghost || !Eligible(player) || Hit(id) || !Intersects(player.Hitbox))
                continue;
            hits[id / 8] |= (byte)(1 << (id % 8));
            if (id == Main.myPlayer)
                confirmedThisTick = true;
            Projectile.netUpdate = true;
        }
    }

    private bool Hit(int id) => (hits[id / 8] & (1 << (id % 8))) != 0;

    private bool Intersects(Rectangle box)
    {
        float distance = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(),
            Start, EndPoint, Width, ref distance);
    }

    // Terraria applies hostile projectile damage on the victim's machine.
    public override bool? CanDamage() => confirmedThisTick ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        confirmedThisTick && targetHitbox == Main.LocalPlayer.Hitbox;

    protected void Beam(float width, Color color)
    {
        Texture2D strip = ModContent.Request<Texture2D>("FracturedRefrain/Content/Projectiles/SatelliteBeam").Value;
        Main.spriteBatch.Draw(strip, Start - Main.screenPosition, null, color, Projectile.velocity.ToRotation(),
            new Vector2(0, strip.Height / 2f), new Vector2(Vector2.Distance(Start, EndPoint) / strip.Width,
                width / strip.Height), SpriteEffects.None, 0);
    }
}
