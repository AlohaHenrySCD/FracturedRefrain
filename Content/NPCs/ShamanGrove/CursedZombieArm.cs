using System;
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

internal sealed class CursedZombieArm : SwampEnemy
{
    private ArmWeapon Weapon => (ArmWeapon)NPC.ai[0];
    private int Timer => (int)NPC.ai[1];
    // Preserve the summoner's identity across turns and NPC slot reuse.
    internal float SpawnId => Math.Abs(NPC.ai[2]);
    private int Facing => Timer == 0 || NPC.ai[2] == 0 ? NPC.spriteDirection : Math.Sign(NPC.ai[2]);
    private int Windup => Weapon switch { ArmWeapon.Sword => 28, ArmWeapon.Bow => 42, _ => 48 };
    private int Recovery => Weapon switch
    {
        ArmWeapon.Sword => 80,
        ArmWeapon.Bow => 88,
        ArmWeapon.CrystalStaff => 112,
        _ => 168
    };
    private const int Crack = -106;
    private bool Whipping => Weapon == ArmWeapon.SummoningStaff && Timer >= Crack - 24 && Timer < Crack + CursedLash.Duration;

    public override void SetStaticDefaults() => Main.npcFrameCount[Type] = 6;

    public override void SetDefaults()
    {
        NPC.width = 36;
        NPC.height = 20;
        NPC.aiStyle = -1;
        NPC.lifeMax = 640;
        NPC.defense = 38;
        NPC.damage = 42;
        NPC.knockBackResist = .72f;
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

    protected override void Hunt(Player target)
    {
        Vector2 delta = target.Center - NPC.Center;
        int forward = delta.X >= 0 ? 1 : -1;
        ref float timer = ref NPC.ai[1];
        if (timer > 0)
        {
            NPC.velocity.X *= .75f;
            if (--timer == 0)
            {
                timer = -Recovery;
                if (Weapon == ArmWeapon.Sword)
                    NPC.velocity = new(Facing * 6.6f, -5.3f);
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    Attack(target);
                Sync();
            }
            return;
        }
        if (timer < 0)
        {
            timer++;
            if (Weapon == ArmWeapon.SummoningStaff && timer == Crack - 24)
            {
                if (delta.LengthSquared() > 264 * 264)
                    timer = Crack + CursedLash.Duration;
                else
                    NPC.ai[2] = forward * SpawnId;
                Sync();
            }
            if (Whipping)
            {
                NPC.velocity.X *= .75f;
                if (timer == Crack && Main.netMode != NetmodeID.MultiplayerClient)
                    Fire<CursedLash>(Grip, Aim(target), CursedLash.RawDamage);
                return;
            }
        }
        if (NPC.velocity.Y != 0)
            return;
        int range = Weapon switch { ArmWeapon.Sword => 230, ArmWeapon.SummoningStaff => 500, _ => 620 };
        if (timer == 0 && delta.LengthSquared() < range * range &&
            (Weapon != ArmWeapon.Sword || Math.Abs(delta.Y) < 110))
        {
            timer = Windup;
            NPC.ai[2] = forward * SpawnId;
            Sync();
            return;
        }
        float speed = Weapon is ArmWeapon.Bow or ArmWeapon.CrystalStaff && Math.Abs(delta.X) < 300 ? 0 : 1.85f;
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, forward * speed, .12f);
        if (NPC.collideX)
            NPC.velocity.Y = -5;
    }

    private Vector2 Aim(Player target)
    {
        Vector2 delta = target.Center - Grip;
        if (Weapon == ArmWeapon.Bow)
        {
            float ticks = delta.Length() / CursedBoneArrow.Speed;
            delta.Y -= CursedBoneArrow.Gravity * ticks * (ticks + 1) * .5f;
        }
        return delta.SafeNormalize(Vector2.UnitX * Facing);
    }

    private void Attack(Player target)
    {
        switch (Weapon)
        {
            case ArmWeapon.Sword:
                Fire<CursedSlash>(Grip + new Vector2(Facing * 46, 0), new(Facing * 9, 0), CursedSlash.RawDamage);
                break;
            case ArmWeapon.Bow:
                Fire<CursedBoneArrow>(Grip, Aim(target) * CursedBoneArrow.Speed, CursedBoneArrow.RawDamage);
                break;
            case ArmWeapon.CrystalStaff:
                Vector2 direction = (target.Center - StaffTip).SafeNormalize(Vector2.UnitX * Facing);
                for (int i = -1; i <= 1; i++)
                    Fire<CursedOrb>(StaffTip, direction.RotatedBy(.18f * i) * 6.4f, CursedOrb.RawDamage);
                break;
            case ArmWeapon.SummoningStaff:
                if (CursedFamiliar.CanSummon(NPC.whoAmI))
                    Fire<CursedFamiliar>(StaffTip, Vector2.Zero, CursedFamiliar.RawDamage);
                break;
        }
    }

    private void Fire<T>(Vector2 origin, Vector2 velocity, int damage) where T : ModProjectile
    {
        // Vanilla evicts an existing projectile when no slot remains.
        if (Projectile.GetNextSlot() < Main.maxProjectiles)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity, ModContent.ProjectileType<T>(),
                damage, 0, Main.myPlayer, NPC.whoAmI, Side, SpawnId);
    }

    private float Raise => Timer > 0 ? Math.Min(1, (Windup - Timer) / 12f) : Whipping ? 1 :
        Math.Clamp(1 - (Timer + Recovery) / 16f, 0, 1);
    private float Lift => Weapon == ArmWeapon.Bow ? 14 + 3 * Raise : 12 * Raise;
    private float Tilt => -Facing * Lift * .05f;
    private Vector2 Palm => NPC.Center + new Vector2(0, -Lift);
    internal Vector2 Grip => Palm + new Vector2(13 * Facing, 4).RotatedBy(Tilt);
    private float StaffAngle => Facing * (.78f - .7f * Raise);
    private Vector2 StaffTip => Grip + new Vector2(0, -42).RotatedBy(StaffAngle);
    private float SwordAngle => Facing * MathHelper.Lerp(.82f,
        MathHelper.SmoothStep(-1.15f, 1.72f, (8 + (Timer > 0 ? -Timer : Timer + Recovery)) / 10f), Raise);
    private float HandleAngle => Facing * MathHelper.SmoothStep(-1.2f, 1.55f, (Timer - Crack + 8) / 12f);
    internal Vector2 LashStart => Grip + new Vector2(0, -20).RotatedBy(HandleAngle);

    protected override void Visuals()
    {
        if (Timer == -Recovery)
            SoundEngine.PlaySound(Weapon switch
            {
                ArmWeapon.Sword => SoundID.Item1,
                ArmWeapon.Bow => SoundID.Item5,
                _ => SoundID.Item8
            }, Grip);
        if (Weapon == ArmWeapon.Sword && (Timer is > 0 and <= 8 || Timer is >= -80 and <= -77))
        {
            Vector2 blade = new Vector2(0, -48).RotatedBy(SwordAngle);
            Dust.NewDustPerfect(Grip + blade, DustID.PurpleTorch, -blade * .04f).noGravity = true;
        }
        if (Timer > 0 && Weapon is ArmWeapon.CrystalStaff or ArmWeapon.SummoningStaff)
        {
            float charge = 1 - Timer / (float)Windup;
            Vector2 ring = (Timer * .53f).ToRotationVector2() * (24 - 20 * charge);
            Dust.NewDustPerfect(StaffTip + ring, DustID.PurpleTorch, -ring * .16f).noGravity = true;
            Lighting.AddLight(StaffTip, new Vector3(.7f, .28f, 1) * charge);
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
        SpriteEffects flip = Facing > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        batch.Draw(TextureAssets.Npc[Type].Value, Palm - screenPos, NPC.frame, drawColor, Tilt,
            new Vector2(28, 18), 1, flip, 0);
        Vector2 hand = Grip - screenPos;
        Color tint = Color.Lerp(drawColor, Color.White, .35f);
        if (Weapon == ArmWeapon.Bow)
        {
            Vector2 aim = NPC.HasValidTarget ? Aim(Main.player[NPC.target]) : Vector2.UnitX * Facing;
            Vector2 nock = hand - aim * (10 + (Timer > 0 ? 18 * (1 - Timer / (float)Windup) : 0));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector2 stringLine = hand - aim * 10 + aim.RotatedBy(MathHelper.PiOver2) * sign * 26 - nock;
                batch.Draw(TextureAssets.MagicPixel.Value, nock, null, tint, stringLine.ToRotation(),
                    Vector2.Zero, new Vector2(stringLine.Length(), 1), SpriteEffects.None, 0);
            }
            if (Timer > 0)
                batch.Draw(TextureAssets.Projectile[ModContent.ProjectileType<CursedBoneArrow>()].Value,
                    nock, null, tint, aim.ToRotation(), new Vector2(0, 6), 1, SpriteEffects.None, 0);
            batch.Draw(Asset("Bow"), hand, null, tint, aim.ToRotation(), new Vector2(21, 29), 1, SpriteEffects.None, 0);
        }
        else
        {
            float angle = StaffAngle;
            if (Weapon == ArmWeapon.Sword)
                angle = SwordAngle;
            if (Whipping)
                angle = HandleAngle;
            Texture2D weapon = Asset(Whipping ? "WhipHandle" : Weapon.ToString());
            batch.Draw(weapon, hand, null, tint, angle, new Vector2(weapon.Width / 2f, weapon.Height - 11),
                1, Facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }
        batch.Draw(Asset("Knuckles"), hand, null, drawColor, Tilt, new Vector2(7, 6), 1, flip, 0);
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
            NPC.frame.Y = frameHeight * (Timer > 0 || Whipping ? 4 : NPC.velocity.Y != 0 ? 5 : (int)(++NPC.frameCounter / 6) % 4);
    }
}
