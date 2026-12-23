using System;
using System.IO;
using FracturedRefrain.Content.Items.Weapons;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class ChalkStroke : ModProjectile
{
    internal const int Speed = 8;
    private const int FlightTicks = 18 * 16 / Speed;
    private const int DrawTicks = 42;
    private const int MaxLength = 10 * 16;

    private readonly Vector2[] points = new Vector2[DrawTicks];
    private int count;
    private int drawAge;
    private float length;
    private Vector2 screenStart;
    private bool Flying => Projectile.ai[0] > 0f;

    public override void SetStaticDefaults()
    {
        // The previous stroke may expire while the next one is being drawn.
        ProjectileID.Sets.DontCancelChannelOnKill[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 8;
        Projectile.aiStyle = -1;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.ownerHitCheck = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 120;
    }

    public override bool? CanDamage() => Flying && count >= 2 ? null : false;
    public override bool? CanCutTiles() => false;
    public override bool ShouldUpdatePosition() => Flying;

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers || !Main.player[Projectile.owner].active
            || Main.player[Projectile.owner].dead)
        {
            Projectile.Kill();
            return;
        }

        if (Flying)
        {
            Projectile.tileCollide = true;
            if (++Projectile.ai[0] > FlightTicks)
                Projectile.Kill();
            return;
        }

        if (Projectile.owner != Main.myPlayer)
            return;

        Player player = Main.player[Projectile.owner];
        bool holdingChalk = player.HeldItem.type == ModContent.ItemType<TruantChalk>();
        if (!holdingChalk || player.noItems || player.CCed || player.silence)
        {
            if (holdingChalk)
                player.channel = false;
            Projectile.Kill();
            return;
        }

        Vector2 worldMin = new(16f);
        Vector2 worldMax = new Vector2(Main.maxTilesX - 1, Main.maxTilesY - 1) * 16f;
        Vector2 cursor = Vector2.Clamp(Main.MouseWorld, worldMin, worldMax);
        // Sample in screen space so walking with the camera does not draw a line.
        if (drawAge == 0)
        {
            screenStart = cursor - Main.screenPosition;
            points[0] = Vector2.Zero;
            count = 1;
        }
        Projectile.Center = Vector2.Clamp(Main.screenPosition + screenStart, worldMin, worldMax);
        bool full = Sample(cursor - Projectile.Center);
        drawAge++;
        if (!player.channel || full || drawAge >= DrawTicks)
        {
            Launch(player, cursor);
            return;
        }

        if (player.itemAnimation < 2)
            player.SetDummyItemTime(2);
        if (drawAge == 1 || drawAge % 6 == 0)
            Projectile.netUpdate = true;
    }

    private bool Sample(Vector2 offset)
    {
        if (count >= points.Length)
            return true;

        Vector2 last = points[count - 1];
        Vector2 delta = new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y)) - last;
        float distance = delta.Length();
        if (distance < 3f)
            return false;

        float remaining = MaxLength - length;
        if (distance >= remaining)
        {
            // Truncate towards the previous point to keep the quantized line inside the budget.
            delta *= remaining / distance;
            delta = new Vector2((int)delta.X, (int)delta.Y);
            if (delta != Vector2.Zero)
                points[count++] = last + delta;
            return true;
        }

        length += distance;
        points[count++] = last + delta;
        return false;
    }

    private void Launch(Player player, Vector2 cursor)
    {
        if (count == 1)
            points[count++] = new Vector2(24f, 0f);

        // Only the shape transfers from the preview. A distant cursor cannot spawn a hit behind a wall.
        Vector2 min = points[0], max = points[0];
        for (int i = 1; i < count; i++)
        {
            min = Vector2.Min(min, points[i]);
            max = Vector2.Max(max, points[i]);
        }
        Vector2 center = ((min + max) * 0.5f).Floor();
        for (int i = 0; i < count; i++)
            points[i] -= center;

        player.channel = false;
        player.SetDummyItemTime(TruantChalk.ShotInterval);
        Projectile.Center = player.Center;
        Projectile.velocity = (cursor - player.Center).SafeNormalize(Vector2.UnitX * player.direction) * Speed;
        Projectile.tileCollide = true;
        Projectile.ai[0] = 1f;
        Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)count);
        for (int i = 0; i < count; i++)
        {
            writer.Write((short)points[i].X);
            writer.Write((short)points[i].Y);
        }
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        long available = reader.BaseStream.Length - reader.BaseStream.Position;
        int size = available > 0 ? reader.ReadByte() : -1;
        if (size < 0 || size > points.Length || available < 1 + size * 4 || (Flying && size < 2)
            || !float.IsFinite(Projectile.ai[0]) || Projectile.ai[0] < 0 || Projectile.ai[0] > FlightTicks)
        {
            Projectile.active = false;
            return;
        }

        float total = 0f;
        for (int i = 0; i < size; i++)
        {
            Vector2 point = new(reader.ReadInt16(), reader.ReadInt16());
            if (i > 0)
                total += Vector2.Distance(points[i - 1], point);
            if (Math.Abs(point.X) > MaxLength || Math.Abs(point.Y) > MaxLength || total > MaxLength + 0.001f)
            {
                Projectile.active = false;
                return;
            }
            points[i] = point;
        }
        count = size;
    }

    public override bool? CanHitNPC(NPC target)
    {
        // All segments sharing one life pool count as one enemy.
        if ((uint)target.realLife < Main.maxNPCs && Projectile.localNPCImmunity[target.realLife] != 0)
            return false;
        // Vanilla skips ownerHitCheck for enemies that can move through tiles.
        if (target.noTileCollide)
        {
            Player owner = Main.player[Projectile.owner];
            if (!Collision.CanHitLine(owner.position, owner.width, owner.height,
                target.position, target.width, target.height))
                return false;
        }
        return null;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if ((uint)target.realLife < Main.maxNPCs)
            Projectile.localNPCImmunity[target.realLife] = -1;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = 1; i < count; i++)
        {
            float contact = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center + points[i - 1], Projectile.Center + points[i], 8f, ref contact))
                return Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.TopLeft(),
                    targetHitbox.Width, targetHitbox.Height);
        }
        return false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || count == 0)
            return false;

        Texture2D dot = TextureAssets.Projectile[Type].Value;
        Vector2 origin = Projectile.Center - Main.screenPosition;
        Vector2 pivot = dot.Size() / 2;
        bool flying = Flying;
        float age = Projectile.ai[0];
        Color color = flying ? Color.White : new Color(160, 209, 251) * 0.72f;
        int stamp = 0;
        for (int i = 0; i < count; i++)
        {
            Vector2 start = i == 0 ? points[0] : points[i - 1];
            int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(start, points[i]) / 3f));
            for (int step = 1; step <= steps; step++)
            {
                Vector2 position = origin + Vector2.Lerp(start, points[i], step / (float)steps);
                // Shed a few grains, never a second outline or a fill inside a closed stroke.
                if (flying && stamp % 8 == 0 && stamp < 80)
                {
                    float drift = ((int)age + stamp / 8 * 3) % 7 / 7f;
                    Vector2 fleck = position - Projectile.velocity * Math.Min(age, 0.8f + drift * 2f);
                    fleck.Y += drift * drift * 6f;
                    Main.EntitySpriteDraw(dot, fleck, null, new Color(148, 211, 255) * (0.75f - 0.6f * drift),
                        drift, pivot, 0.45f - 0.2f * drift, SpriteEffects.None);
                }
                stamp++;
                Main.EntitySpriteDraw(dot, position, null, color, 0f, pivot, 1f, SpriteEffects.None);
            }
        }

        // At release the tip glint races back along the recorded stroke, including a tap's short line.
        if ((!flying || age <= 6) && ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D glint))
        {
            float sample = (count - 1) * Math.Clamp((6f - age) / 5f, 0f, 1f);
            int index = (int)sample;
            Vector2 point = Vector2.Lerp(points[index], points[Math.Min(index + 1, count - 1)], sample - index);
            Main.EntitySpriteDraw(glint, origin + point, null, new Color(177, 235, 255, 0),
                0f, glint.Size() / 2, (flying ? 32f : 20f) / glint.Width, SpriteEffects.None);
        }
        return false;
    }
}
