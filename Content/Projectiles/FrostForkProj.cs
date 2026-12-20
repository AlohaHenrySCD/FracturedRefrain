using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class FrostForkProj : ModProjectile
{
    private const int MaxForks = 6;
    private const int ChargeInterval = 14;
    private const int ShotInterval = 5;
    private const float Radius = 76f;

    // One ring shares a hit cooldown across its forks. Each shot becomes an independent projectile.
    private int ForkCount => (int)Projectile.ai[0];
    private ref float Angle => ref Projectile.ai[1];
    private ref float Timer => ref Projectile.ai[2];

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.aiStyle = -1;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 120;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => ForkCount == 0;

    public override void AI()
    {
        if (ForkCount == 0)
        {
            if (Main.netMode != NetmodeID.Server)
                FlightEffects();
            return;
        }

        Player player = Main.player[Projectile.owner];
        bool owner = Projectile.owner == Main.myPlayer;
        if (!player.active || player.dead || (owner && (player.noItems || player.CCed || player.silence
            || player.HeldItem.type != ModContent.ItemType<FrostFork>())))
        {
            Projectile.Kill();
            return;
        }

        Projectile.Center = player.Center;
        Projectile.tileCollide = false;
        Projectile.ownerHitCheck = true;
        Projectile.penetrate = -1;
        Projectile.localNPCHitCooldown = 18;
        Projectile.timeLeft = 2;
        Angle = MathHelper.WrapAngle(Angle + 0.13f);

        if (!owner)
            return;

        if (player.itemAnimation < 2)
            player.SetDummyItemTime(2);

        // A negative timer keeps the volley going even if the button is pressed again.
        if (Timer < 0f)
        {
            if (++Timer == 0f)
                Fire(player);
        }
        else if (!player.channel)
        {
            Fire(player);
        }
        else if (ForkCount < MaxForks && ++Timer >= ChargeInterval)
        {
            Timer = 0f;
            if (player.CheckMana(player.HeldItem, pay: true))
            {
                player.manaRegenDelay = (int)player.maxRegenDelay;
                Projectile.ai[0]++;
                Projectile.netUpdate = true;
            }
        }
    }

    private void Fire(Player player)
    {
        Vector2 origin = Projectile.Center + Offset(ForkCount - 1);
        if (!Collision.CanHitLine(player.Center, 1, 1, origin, 1, 1))
            origin = player.Center;

        Vector2 aim = (Main.MouseWorld - origin).SafeNormalize(Vector2.UnitX * player.direction);
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), origin, aim * player.HeldItem.shootSpeed,
            Type, Projectile.damage, Projectile.knockBack, Projectile.owner);

        if (ForkCount == 1)
        {
            Projectile.Kill();
            return;
        }

        Projectile.ai[0]--;
        Timer = -ShotInterval;
        Projectile.netUpdate = true;
    }

    private Vector2 Offset(int index) =>
        (Angle + MathHelper.TwoPi * index / ForkCount).ToRotationVector2() * Radius;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (ForkCount == 0)
            return null;

        for (int i = 0; i < ForkCount; i++)
        {
            Vector2 offset = Offset(i);
            Vector2 center = Projectile.Center + offset;
            Vector2 halfLength = offset * (26f / Radius);
            float point = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                center - halfLength, center + halfLength, 14f, ref point))
                return true;
        }
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Frostburn2, 180);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Color color = Color.Lerp(lightColor, Color.White, 0.7f);
        if (ForkCount == 0)
        {
            float rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
            for (int i = 3; i >= 0; i--)
            {
                Vector2 position = Projectile.Center - Projectile.velocity * (i * 0.6f);
                Main.EntitySpriteDraw(texture, position - Main.screenPosition, null,
                    color * (i == 0 ? 1f : (4 - i) * 0.14f), rotation, texture.Size() / 2f, 1f, SpriteEffects.None);
            }
        }
        else
        {
            for (int i = 0; i < ForkCount; i++)
            {
                Vector2 offset = Offset(i);
                Main.EntitySpriteDraw(texture, Projectile.Center + offset - Main.screenPosition, null,
                    color, offset.ToRotation() + MathHelper.PiOver4, texture.Size() / 2f, 1f, SpriteEffects.None);
            }
        }
        return false;
    }

    private void FlightEffects()
    {
        if (Projectile.timeLeft == 120)
            SoundEngine.PlaySound(SoundID.Item30, Projectile.Center);

        Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.IceTorch);
        dust.noGravity = true;
        dust.velocity *= 0.3f;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server || ForkCount > 0)
            return;

        SoundEngine.PlaySound(SoundID.Shatter, Projectile.Center);
        for (int i = 0; i < 10; i++)
        {
            Dust.NewDustPerfect(Projectile.Center, DustID.Ice, Main.rand.NextVector2Circular(4f, 4f));
        }
    }
}
