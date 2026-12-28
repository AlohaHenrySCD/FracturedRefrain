using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class FrostForkProj : ModProjectile
{
    private const int MaxForks = 6;
    private const int ChargeInterval = 14;
    private const int ShotInterval = 3;
    internal const int Empty = -1;
    // ai[0] below Empty describes a shard fan, offset by the excluded enemy root + 1.
    private const int Shards = -2;
    private readonly Vector2[] shardTips = new Vector2[3];
    private static readonly Color Ice = new(88, 207, 255);
    private bool Burst => Projectile.ai[0] <= Shards;
    private bool Flying => Projectile.ai[0] == 0;
    private bool Owner => Projectile.owner < Main.maxPlayers && Projectile.owner == Main.myPlayer;
    private const float RadiusX = 58f;
    private const float RadiusY = 12f;

    private readonly record struct OrbitFork(Vector2 Center, float Depth)
    {
        public float Perspective => (Depth + 1f) * 0.5f;
        public float Scale => MathHelper.Lerp(0.75f, 1.12f, Perspective);
    }

    // One ring shares a hit cooldown across its forks. Each shot becomes an independent projectile.
    // 7..12 count down a fully charged volley, even if the player releases midway.
    private bool FullVolley => Projectile.ai[0] > MaxForks;
    private int ForkCount => Math.Clamp((int)Projectile.ai[0] - (FullVolley ? MaxForks : 0), 0, MaxForks);
    // A flying lance reuses the orbit angle for the chosen target + 1 (-1 for an unguided full shot).
    private bool Refracted => Flying && Angle != 0;
    private static readonly Color Prism = new(201, 156, 255);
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

    public override bool ShouldUpdatePosition() => Flying;
    public override bool? CanDamage() => Projectile.ai[0] == Empty || (Burst && Timer > 5) ? false : null;

    public override void AI()
    {
        if (Burst)
        {
            Projectile.tileCollide = false;
            Projectile.penetrate = -1;
            if (++Timer > 11)
            {
                Projectile.Kill();
                return;
            }
            if (Timer <= 3 || shardTips[1] == Vector2.Zero)
            {
                for (int i = -1; i <= 1; i++)
                    shardTips[i + 1] = Tip(i);
            }
            if (Main.netMode != NetmodeID.Server && Timer == 1)
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = .32f }, Projectile.Center);
            return;
        }
        if (Flying)
        {
            if (Angle > 0 && Angle <= Main.maxNPCs && Timer == 0 && Projectile.timeLeft > 90)
            {
                NPC target = Main.npc[(int)Angle - 1];
                if (target.CanBeChasedBy(Projectile) && Collision.CanHitLine(Projectile.Center, 1, 1, target.Center, 1, 1))
                {
                    float turn = MathHelper.WrapAngle((target.Center - Projectile.Center).ToRotation() - Projectile.velocity.ToRotation());
                    Projectile.velocity = Projectile.velocity.RotatedBy(Math.Clamp(turn, -.085f, .085f));
                }
            }
            if (Main.netMode != NetmodeID.Server)
                FlightEffects();
            return;
        }

        Player player = Main.player[Projectile.owner];
        if (!player.active || player.dead || (Owner && (player.noItems || player.CCed || player.silence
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
        Angle = MathHelper.WrapAngle(Angle + (Timer < 0 ? .045f : .10f));
        if (Main.netMode != NetmodeID.Server && Projectile.localAI[0] < ForkCount)
            SoundEngine.PlaySound(SoundID.Item30 with { Volume = .25f, Pitch = -.45f + ForkCount * .12f }, player.Center);
        Projectile.localAI[0] = ForkCount;
        if (!Owner) return;
        if (player.itemAnimation < 2)
            player.SetDummyItemTime(2);

        // Once a volley begins, the remaining lances fire even if the player releases.
        if (Timer < 0)
        {
            if (++Timer == 0) Fire(player);
            return;
        }
        if (!player.channel)
        {
            if (ForkCount == 0) Projectile.Kill();
            else Fire(player);
            return;
        }
        if (++Timer < ChargeInterval) return;
        Timer = 0;
        if (!AddFork(player))
        {
            if (ForkCount == 0) Projectile.Kill();
            else Fire(player);
        }
        else if (ForkCount == MaxForks)
            Timer = -ShotInterval;
    }

    private bool AddFork(Player player)
    {
        if (!player.CheckMana(player.HeldItem, pay: true)) return false;
        player.manaRegenDelay = (int)player.maxRegenDelay;
        int count = ForkCount + 1;
        Projectile.ai[0] = count == MaxForks ? MaxForks * 2 : count;
        Projectile.netUpdate = true;
        return true;
    }

    private int Focus(Vector2 origin)
    {
        float best = 112 * 112;
        int slot = -1;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            float distance = Vector2.DistanceSquared(npc.Center, Main.MouseWorld);
            if (distance >= best || !npc.CanBeChasedBy(Projectile) || !npc.WithinRange(origin, 800)
                || !Collision.CanHitLine(origin, 1, 1, npc.Center, 1, 1)) continue;
            best = distance;
            slot = npc.whoAmI + 1;
        }
        return slot;
    }

    private void Fire(Player player)
    {
        Vector2 origin = GetFork(ForkCount - 1).Center;
        if (!Collision.CanHitLine(player.Center, 1, 1, origin, 1, 1))
            origin = player.Center;

        Vector2 aim = (Main.MouseWorld - origin).SafeNormalize(Vector2.UnitX * player.direction);
        int focus = FullVolley ? Focus(origin) : 0;
        int power = FullVolley ? (int)MathF.Round(Projectile.damage * 1.45f) : Projectile.damage;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), origin, aim * player.HeldItem.shootSpeed,
            Type, power, Projectile.knockBack, Projectile.owner, ai1: focus);

        if (ForkCount == 1)
        {
            Projectile.ai[0] = Empty;
            Timer = 0;
            if (!player.channel || !AddFork(player)) Projectile.Kill();
            return;
        }
        Projectile.ai[0]--;
        Timer = -ShotInterval;
        Projectile.netUpdate = true;
    }

    private OrbitFork GetFork(int index)
    {
        float theta = Angle + MathHelper.TwoPi * index / MaxForks;
        (float depth, float x) = MathF.SinCos(theta);
        Vector2 offset = new(x * RadiusX, depth * RadiusY * Main.player[Projectile.owner].gravDir);
        return new OrbitFork(Projectile.Center + offset, depth);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Burst)
        {
            for (int i = -1; i <= 1; i++)
            {
                float point = 0;
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                    Projectile.Center, shardTips[i + 1], 9f, ref point))
                    return Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.Center.ToVector2(), 1, 1);
            }
            return false;
        }
        if (Flying)
        {
            Vector2 half = Projectile.velocity.SafeNormalize(Vector2.UnitX) * 22;
            float point = 0;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center - half, Projectile.Center + half, 14f, ref point)
                && Collision.CanHitLine(Projectile.Center, 1, 1, targetHitbox.Center.ToVector2(), 1, 1);
        }

        for (int i = 0; i < ForkCount; i++)
        {
            OrbitFork fork = GetFork(i);
            Vector2 halfLength = Vector2.UnitY * (24f * fork.Scale);
            float point = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                fork.Center - halfLength, fork.Center + halfLength, 14f, ref point))
                return true;
        }
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.Frostburn2, 180);
        if (Flying) Crack(SeekingMagicProjectile.Root(target) + 1);
        if (Burst && Owner)
        {
            Projectile.friendly = false;
            Timer = 6;
            for (int i = -1; i <= 1; i++)
                shardTips[i + 1] = Tip(i);
            Projectile.netUpdate = true;
        }
    }

    public override bool? CanHitNPC(NPC target) =>
        Burst && (Timer > 5 || Shards - Projectile.ai[0] == SeekingMagicProjectile.Root(target) + 1) ? false : null;

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Flying) Crack(0, oldVelocity.ToRotation() + MathHelper.Pi);
        return true;
    }

    private void Crack(int ignored, float? angle = null)
    {
        if (!Owner || Timer != 0) return;
        Timer = 1;
        Projectile.netUpdate = true;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero, Type,
            Math.Max(1, Projectile.damage * 3 / 10), Projectile.knockBack * .4f, Projectile.owner,
            Shards - ignored, angle ?? Projectile.velocity.ToRotation(), 0);
    }

    private Vector2 Tip(int i)
    {
        Vector2 direction = (Angle + i * 1.08f).ToRotationVector2();
        float reach = (i == 0 ? 64 : 48) * Math.Min(1, Timer / 3);
        while (reach > 0 && !Collision.CanHitLine(Projectile.Center, 1, 1, Projectile.Center + direction * reach, 1, 1))
            reach -= 8;
        return Projectile.Center + direction * Math.Max(0, reach);
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        Projectile.hide = ForkCount > 0;
        if (Projectile.hide)
            overPlayers.Add(index);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        if (Burst)
        {
            if (Timer == 0 || shardTips[1] == Vector2.Zero) return false;
            float fade = Math.Clamp((11 - Timer) / 6, 0, 1);
            WeaponLight.Ring(Projectile.Center, Timer * 9, Ice, .42f * fade, .7f, Angle);
            WeaponLight.Star(Projectile.Center, 66 * fade, Color.White, .82f * fade, Angle);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 tip = shardTips[i + 1];
                WeaponLight.Streak(Projectile.Center, tip, 23, Ice, .84f * fade);
                WeaponLight.Beam(Projectile.Center, tip, 9, Color.White, .72f * fade);
                WeaponLight.Star(tip, 21, Ice, fade, Angle + i * 1.08f);
            }
            return false;
        }
        if (!Flying)
        {
            DrawOrbit();
            return false;
        }

        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Color color = Color.Lerp(lightColor, Color.White, 0.7f);
        float rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
        if (Refracted)
        {
            Vector2 side = Projectile.velocity.RotatedBy(MathHelper.PiOver2) * .54f;
            Vector2 tip = Projectile.Center + Projectile.velocity;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 facet = Projectile.Center - Projectile.velocity * .5f + side * s;
                Color tint = s < 0 ? Ice : Prism;
                WeaponLight.Streak(Projectile.Center - Projectile.velocity * 3, facet, 16, tint, .53f);
                WeaponLight.Streak(facet, tip, 11, tint, .79f);
            }
        }
        WeaponLight.Streak(Projectile.Center - Projectile.velocity * 4, Projectile.Center, 33, Ice, .75f);
        WeaponLight.Star(Projectile.Center + Projectile.velocity, 36, Color.White, .76f, rotation);
        for (int i = 3; i >= 0; i--)
        {
            Vector2 position = Projectile.Center - Projectile.velocity * (i * 0.6f);
            Main.EntitySpriteDraw(texture, position - Main.screenPosition, null,
                color * (i == 0 ? 1f : (4 - i) * 0.14f), rotation, texture.Size() / 2f, 1f, SpriteEffects.None);
        }
        return false;
    }

    internal void DrawOrbit(List<DrawData> backLayer = null)
    {
        Span<OrbitFork> forks = stackalloc OrbitFork[MaxForks];
        int count = 0;
        for (int i = 0; i < ForkCount; i++)
        {
            OrbitFork fork = GetFork(i);
            if ((fork.Depth < 0f) == (backLayer != null))
                forks[count++] = fork;
        }

        if (count == 0)
            return;

        forks = forks[..count];
        forks.Sort(static (a, b) => a.Depth.CompareTo(b.Depth));
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Color color = Color.Lerp(Lighting.GetColor(Projectile.Center.ToTileCoordinates()), Color.White, 0.7f);
        float rotation = -MathHelper.PiOver4;
        if (Main.player[Projectile.owner].gravDir < 0f)
            rotation += MathHelper.Pi;

        foreach (OrbitFork fork in forks)
        {
            float brightness = MathHelper.Lerp(0.62f, 1f, fork.Perspective);
            if (backLayer == null)
            {
                Vector2 tip = fork.Center + (rotation - MathHelper.PiOver4).ToRotationVector2() * (24 * fork.Scale);
                WeaponLight.Glow(tip, 36 * fork.Scale, Ice, .36f * brightness);
                WeaponLight.Star(tip, Timer < 0 ? 38 : 19, Ice, brightness, Angle);
                if (FullVolley)
                {
                    WeaponLight.Streak(fork.Center, tip, 16, Prism, .81f * brightness);
                    WeaponLight.Star(tip, 43 * fork.Scale, Prism, .8f, -Angle);
                }
            }
            DrawData data = new(texture, fork.Center - Main.screenPosition, null, color * brightness,
                rotation, texture.Size() / 2f, fork.Scale, SpriteEffects.None) { ignorePlayerRotation = true };
            if (backLayer != null)
                backLayer.Add(data);
            else
                Main.EntitySpriteDraw(data);
        }
    }

    private void FlightEffects()
    {
        if (Projectile.timeLeft == 120)
            SoundEngine.PlaySound(SoundID.Item30 with { Volume = .48f }, Projectile.Center);

        Dust dust = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.IceTorch);
        dust.noGravity = true;
        dust.velocity *= 0.3f;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server || !Flying)
            return;

        for (int i = 0; i < 10; i++)
        {
            Dust.NewDustPerfect(Projectile.Center, DustID.Ice, Main.rand.NextVector2Circular(4f, 4f));
        }
    }
}
