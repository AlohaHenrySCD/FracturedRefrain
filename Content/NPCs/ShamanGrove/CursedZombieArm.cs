using System;
using System.IO;
using FracturedRefrain.Common.ShamanGrove;
using FracturedRefrain.Content.Projectiles.ShamanGrove;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.ShamanGrove;

internal enum ArmWeapon { Sword, Bow, CrystalStaff, SummoningStaff }

// All offsets are in source pixels, measured from the bottom of the crawling fingers.
internal readonly struct ArmPose
{
    internal static readonly Rectangle StringPixel = new(0, 0, 1, 1);
    internal static readonly Vector2 StringOrigin = new(0, .5f);
    internal static readonly Vector2 BodyOrigin = new(28, 32);
    internal readonly int Facing;
    internal readonly float Tilt, Scale, Angle;
    internal readonly Vector2 Pivot, Grip, Aim, Nock;
    internal float BowScale => .76f * Scale;
    internal float WeaponScale => .84f * Scale;
    internal Vector2 ArrowCenter => Nock + Aim * 20;
    internal Vector2 StaffTip => Grip + new Vector2(0, -42 * WeaponScale).RotatedBy(Angle);
    internal Vector2 LashStart => HandleTip(Angle);
    internal Vector2 HandleTip(float angle) => Grip + new Vector2(0, -20 * WeaponScale).RotatedBy(angle);
    internal Vector2 BowTip(int sign) => Grip + new Vector2(-11, sign * 26).RotatedBy(Aim.ToRotation()) * BowScale;

    internal ArmPose(Vector2 bottom, float gfxOffY, float scale, int facing, ArmWeapon weapon,
        float raise, float angle, float draw, Vector2 aim)
    {
        Facing = facing;
        Scale = scale;
        Angle = angle;
        Aim = aim;
        float tilt = weapon == ArmWeapon.Bow ? .58f + .06f * raise : .59f * raise;
        Tilt = -facing * tilt;
        // The raised frame rests on either (36,32) or (50,26) as it rolls back.
        float support = Math.Max(8 * MathF.Sin(tilt), 22 * MathF.Sin(tilt) - 6 * MathF.Cos(tilt));
        Pivot = bottom + new Vector2(0, gfxOffY - support * scale);
        Grip = Pivot + new Vector2(13 * facing, -10).RotatedBy(Tilt) * scale;
        Nock = Grip - aim * MathHelper.Lerp(11 * BowScale, 28 * scale, draw);
    }
}

internal sealed class CursedZombieArm : SwampEnemy
{
    private const int LockTicks = 6, WhipWindup = 18, WhipRecovery = 74;
    private enum Move : byte { Primary, FollowUp, Lash }
    private Move move;
    private Vector2 lockedAim;
    private int whipCooldown, summonCooldown;
    private bool missed;
    private ArmWeapon Weapon => (ArmWeapon)NPC.ai[0];
    private int Timer => (int)NPC.ai[1];
    internal float SpawnId => Math.Abs(NPC.ai[2]);
    private int Facing => NPC.ai[2] < 0 ? -1 : 1;
    internal bool Whipping => move == Move.Lash && Timer != 0;
    private bool BetweenArrows => Weapon == ArmWeapon.Bow && move == Move.FollowUp && Timer == Windup;
    private int Windup => move switch
    {
        Move.Lash => WhipWindup,
        Move.FollowUp => Weapon == ArmWeapon.Bow ? 12 : 16,
        _ => Weapon switch { ArmWeapon.Sword => 20, ArmWeapon.Bow => 28, _ => 32 }
    };
    private int Recovery => move == Move.Lash ? CursedLash.Duration : Weapon switch
    {
        ArmWeapon.Sword => 52, ArmWeapon.Bow => 58, ArmWeapon.CrystalStaff => 76, _ => 110
    };

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 6;

    public override void SetDefaults()
    {
        NPC.width = 36;
        NPC.height = 20;
        NPC.aiStyle = -1;
        NPC.lifeMax = 1500;
        NPC.defense = 44;
        NPC.damage = 50;
        NPC.knockBackResist = .32f;
        NPC.value = Item.buyPrice(silver: 6);
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath2;
    }

    public override void OnSpawn(IEntitySource source)
    {
        base.OnSpawn(source);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC.ai[0] = Main.rand.Next(4);
        NPC.ai[2] = Main.rand.Next(1, 1 << 23);
        Sync();
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)move);
        writer.WriteVector2(lockedAim);
        writer.Write((byte)whipCooldown);
        writer.Write((byte)summonCooldown);
        writer.Write(missed);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        move = (Move)reader.ReadByte();
        lockedAim = reader.ReadVector2();
        whipCooldown = reader.ReadByte();
        summonCooldown = reader.ReadByte();
        missed = reader.ReadBoolean();
    }

    private void Begin(Move next)
    {
        move = next;
        NPC.ai[1] = Windup;
        lockedAim = Vector2.Zero;
        missed = false;
        Sync();
    }

    protected override void Hunt(Player target)
    {
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        Vector2 delta = target.Center - NPC.Center;
        int forward = delta.X >= 0 ? 1 : -1;
        float distance = delta.LengthSquared();
        if (whipCooldown > 0)
            whipCooldown--;
        if (summonCooldown > 0)
            summonCooldown--;

        ref float timer = ref NPC.ai[1];
        if ((timer <= 0 && !Whipping) || BetweenArrows)
        {
            if (lockedAim != Vector2.Zero)
            {
                lockedAim = Vector2.Zero;
                Sync();
            }
            if (timer == 0)
                move = Move.Primary;
        }
        if (authority && lockedAim == Vector2.Zero && Facing != forward)
        {
            NPC.ai[2] = forward * SpawnId;
            Sync();
        }

        if (timer > 0)
        {
            NPC.velocity.X *= .72f;
            if (!authority && timer == 1)
                return;
            timer--;
            if (timer == LockTicks && authority)
            {
                lockedAim = Track(target);
                Sync();
            }
            if (timer == 0)
            {
                timer = -Recovery;
                Attack(distance);
                Sync();
            }
            return;
        }
        if (timer < 0)
        {
            if (Whipping)
            {
                NPC.velocity.X *= .72f;
                if (++timer == 0)
                {
                    move = Move.Primary;
                    lockedAim = Vector2.Zero;
                    timer = -summonCooldown;
                    Sync();
                }
                return;
            }
            timer++;
            if (timer == 0)
                Sync();
            if (authority && Weapon == ArmWeapon.Sword && missed)
            {
                if (distance <= 64 * 64 || timer == -36)
                {
                    missed = false;
                    if (distance is > 64 * 64 and <= 280 * 280 && Math.Abs(delta.Y) < 110)
                    {
                        Begin(Move.FollowUp);
                        return;
                    }
                    Sync();
                }
            }
        }
        if (NPC.velocity.Y != 0)
            return;
        if (authority && Weapon == ArmWeapon.SummoningStaff && whipCooldown == 0 && distance <= 244 * 244)
        {
            Begin(Move.Lash);
            return;
        }
        int range = Weapon switch { ArmWeapon.Sword => 280, ArmWeapon.Bow => 760, ArmWeapon.CrystalStaff => 700, _ => 500 };
        if (authority && timer == 0 && distance <= range * range &&
            (Weapon != ArmWeapon.Sword || Math.Abs(delta.Y) < 110) &&
            (Weapon != ArmWeapon.SummoningStaff || summonCooldown == 0 && CursedFamiliar.CanSummon(NPC.whoAmI)))
        {
            Begin(Move.Primary);
            return;
        }
        float speed = Weapon switch
        {
            ArmWeapon.Bow when Math.Abs(delta.X) < 300 => -3.5f,
            ArmWeapon.Bow when Math.Abs(delta.X) <= 500 => 0,
            ArmWeapon.CrystalStaff when distance < 700 * 700 => Math.Abs(delta.X) < 320 ? -1.4f : 1.4f,
            _ => 3.5f
        };
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, forward * speed, .16f);
        if (NPC.collideX)
            NPC.velocity.Y = -5;
    }

    private Vector2 Track(Player target)
    {
        ArmPose pose = BuildPose(Vector2.UnitX * Facing);
        Vector2 origin = Whipping ? pose.HandleTip(1.55f * Facing) :
            Weapon == ArmWeapon.CrystalStaff ? pose.StaffTip : pose.Grip;
        Vector2 delta = target.Center - origin;
        if (Weapon == ArmWeapon.Bow && move == Move.FollowUp)
            delta += target.velocity * 8;
        delta.X = Facing * Math.Max(1, delta.X * Facing);
        return Weapon switch
        {
            ArmWeapon.Bow => CursedBoneArrow.Aim(delta, 28 * NPC.scale - 20, Facing),
            ArmWeapon.Sword => Vector2.UnitX * Facing,
            _ => delta.SafeNormalize(Vector2.UnitX * Facing)
        };
    }

    private void Attack(float distance)
    {
        ArmPose pose = Pose;
        if (Whipping)
        {
            whipCooldown = WhipRecovery;
            Fire<CursedLash>(pose.LashStart, pose.Aim, CursedLash.RawDamage);
            return;
        }
        switch (Weapon)
        {
            case ArmWeapon.Sword:
                NPC.velocity = new(Facing * 10.5f, -4.5f);
                missed = move == Move.Primary && distance > 64 * 64;
                Fire<CursedSlash>(pose.Grip + pose.Aim * (46 * pose.WeaponScale), pose.Aim * 11, CursedSlash.RawDamage);
                break;
            case ArmWeapon.Bow:
                Fire<CursedBoneArrow>(pose.ArrowCenter, pose.Aim * CursedBoneArrow.Speed, CursedBoneArrow.RawDamage);
                if (move == Move.Primary)
                {
                    Begin(Move.FollowUp);
                    lockedAim = pose.Aim;
                }
                break;
            case ArmWeapon.CrystalStaff:
                for (int i = -1; i <= 1; i++)
                    Fire<CursedOrb>(pose.StaffTip, pose.Aim.RotatedBy(.22f * i) * 8.5f, CursedOrb.RawDamage);
                break;
            case ArmWeapon.SummoningStaff:
                summonCooldown = Recovery;
                if (CursedFamiliar.CanSummon(NPC.whoAmI))
                    Fire<CursedFamiliar>(pose.StaffTip, Vector2.Zero, CursedFamiliar.RawDamage);
                break;
        }
    }

    private void Fire<T>(Vector2 origin, Vector2 velocity, int damage) where T : ModProjectile
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && Projectile.GetNextSlot() < Main.maxProjectiles)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity, ModContent.ProjectileType<T>(),
                damage, 0, Main.myPlayer, NPC.whoAmI, Side, SpawnId);
    }

    private float Raise => Timer > 0 ? (Weapon == ArmWeapon.Bow && move == Move.FollowUp ? 1 :
        Math.Min(1, (Windup - Timer) / 10f)) : Whipping ? 1 :
        Timer < 0 ? Math.Clamp(1 - (Timer + Recovery) / 12f, 0, 1) : 0;

    private ArmPose BuildPose(Vector2 aim)
    {
        int swing = Timer > 0 ? -Timer : Timer + Recovery;
        float angle = Facing * (Whipping ? MathHelper.SmoothStep(-1.2f, 1.55f, (swing + 8) / 10f) :
            Weapon == ArmWeapon.Sword ? MathHelper.Lerp(.82f,
                MathHelper.SmoothStep(-1.15f, 1.72f, (8 + swing) / 10f), Raise) : .78f - .7f * Raise);
        float draw = Timer > 0 ? Math.Min(1, (Windup - Timer) / (float)(Windup - LockTicks)) : swing == 0 ? 1 : 0;
        return new(NPC.Bottom, NPC.gfxOffY, NPC.scale, Facing, Weapon, Raise, angle, draw, aim);
    }

    internal ArmPose Pose => BuildPose(Timer != 0 && lockedAim != Vector2.Zero ? lockedAim :
        Timer > 0 && NPC.HasValidTarget ? Track(Main.player[NPC.target]) : Vector2.UnitX * Facing);

    protected override void Visuals()
    {
        ArmPose pose = Pose;
        if (!Whipping && (Timer == -Recovery || BetweenArrows))
            SoundEngine.PlaySound(Weapon switch
            {
                ArmWeapon.Sword => SoundID.Item1,
                ArmWeapon.Bow => SoundID.Item5,
                _ => SoundID.Item8
            }, pose.Grip);
        if (Weapon == ArmWeapon.Sword && (Timer is > 0 and <= 8 || Timer < 0 && Timer + Recovery <= 3))
        {
            Vector2 blade = new Vector2(0, -48 * pose.WeaponScale).RotatedBy(pose.Angle);
            Dust.NewDustPerfect(pose.Grip + blade, DustID.PurpleTorch, -blade * .04f).noGravity = true;
        }
        if (Timer > 0 && Weapon is ArmWeapon.CrystalStaff or ArmWeapon.SummoningStaff)
        {
            float charge = 1 - Timer / (float)Windup;
            Vector2 ring = (Timer * .53f).ToRotationVector2() * (24 - 20 * charge);
            Vector2 tip = Whipping ? pose.LashStart : pose.StaffTip;
            Dust.NewDustPerfect(tip + ring, DustID.PurpleTorch, -ring * .16f).noGravity = true;
            Lighting.AddLight(tip, new Vector3(.7f, .28f, 1) * charge);
        }
        if (Main.GameUpdateCount % 6 == 0)
            Dust.NewDustPerfect(NPC.Center, DustID.PurpleTorch, new(-NPC.velocity.X * .3f, -1)).noGravity = true;
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D Asset(string name) => ModContent.Request<Texture2D>(
            "FracturedRefrain/Assets/Textures/ShamanGrove/" + name, ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
        ArmPose pose = Pose;
        SpriteEffects flip = Facing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        batch.Draw(TextureAssets.Npc[Type].Value, pose.Pivot - screenPos, NPC.frame, drawColor, pose.Tilt,
            ArmPose.BodyOrigin, pose.Scale, flip, 0);
        Vector2 hand = pose.Grip - screenPos;
        if (Weapon == ArmWeapon.Bow)
        {
            float angle = pose.Aim.ToRotation();
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 line = pose.BowTip(sign) - pose.Nock;
                batch.Draw(TextureAssets.MagicPixel.Value, pose.Nock - screenPos, ArmPose.StringPixel, drawColor,
                    line.ToRotation(), ArmPose.StringOrigin, new Vector2(line.Length(), 1.5f), SpriteEffects.None, 0);
            }
            if (Timer > 0 && !BetweenArrows)
                batch.Draw(TextureAssets.Projectile[ModContent.ProjectileType<CursedBoneArrow>()].Value,
                    pose.ArrowCenter - screenPos, null, drawColor, angle, new Vector2(20, 6), 1, SpriteEffects.None, 0);
            batch.Draw(Asset("Bow"), hand, null, drawColor, angle, new Vector2(21, 29), pose.BowScale, SpriteEffects.None, 0);
        }
        else
        {
            Texture2D weapon = Asset(Whipping ? "WhipHandle" : Weapon.ToString());
            batch.Draw(weapon, hand, null, drawColor, pose.Angle, new Vector2(weapon.Width / 2f, weapon.Height - 11),
                pose.WeaponScale, Facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }
        batch.Draw(Asset("Knuckles"), hand, null, drawColor, pose.Tilt, new Vector2(7, 6), pose.Scale, flip, 0);
        return false;
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < (NPC.life <= 0 ? 14 : 5); i++)
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Shadowflame, hit.HitDirection * 2, -1);
    }

    public override void FindFrame(int frameHeight)
    {
        if (Main.netMode != NetmodeID.Server)
            NPC.frame.Y = frameHeight * (Weapon == ArmWeapon.Bow || Raise > 0 || Timer > 0 ? 4 :
                NPC.velocity.Y != 0 ? 5 : (int)(++NPC.frameCounter / 6) % 4);
    }
}
