using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed class TailorThread : ModProjectile
{
    private const int Reach = 1650;
    private int age;
    private bool grazed;
    private ThreadKind Kind => (ThreadKind)(int)Projectile.ai[0];
    private int Warning => Kind == ThreadKind.Spin ? TailorRules.SpinWarning : TailorRules.Warning;
    private bool Line => Kind is ThreadKind.Cut or ThreadKind.Spin or ThreadKind.Finisher;
    private Vector2 Axis => Projectile.velocity.SafeNormalize(Vector2.UnitX);
    private CrimsonSeamTailor Owner => (uint)Projectile.ai[1] < Main.maxNPCs &&
        Main.npc[(int)Projectile.ai[1]] is { active: true, ModNPC: CrimsonSeamTailor boss } && BelongsTo(boss)
            ? boss : null;

    internal bool BelongsTo(CrimsonSeamTailor boss) =>
        Projectile.ai[1] == boss.NPC.whoAmI && Projectile.ai[2] == boss.Encounter;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3000;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 14;
        Projectile.hostile = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 180;
        Projectile.netImportant = true;
    }

    public override void SendExtraAI(BinaryWriter writer) => writer.Write((short)age);
    public override void ReceiveExtraAI(BinaryReader reader) => age = reader.ReadInt16();
    public override bool? CanHitNPC(NPC target) => false;
    public override bool ShouldUpdatePosition() => !Line && Kind != ThreadKind.Execution &&
        (Kind != ThreadKind.Shuttle || age <= TailorRules.ThrowTicks || age >= TailorRules.RecallTick);

    public override bool? CanDamage()
    {
        if (Kind == ThreadKind.Execution)
            return Owner?.Phase == Act.Sever;
        if (Owner is not { Fighting: true })
            return false;
        return Line && (age < Warning || age >= Warning + TailorRules.CutDuration) ? false : null;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Kind == ThreadKind.Execution)
            return Vector2.Distance(targetHitbox.Center.ToVector2(), Projectile.Center) <= TailorRules.Radius;
        // The returning shuttle can travel farther in a tick than both hitboxes
        // combined. Sweep its square only over the current step.
        if (Kind == ThreadKind.Shuttle && age >= TailorRules.RecallTick)
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft() - Projectile.Size * .5f,
                targetHitbox.Size() + Projectile.Size, Projectile.Center - Projectile.velocity, Projectile.Center);
        if (!Line)
            return null;
        float collision = 0;
        Vector2 span = Axis * Reach;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - span, Projectile.Center + span, 20, ref collision);
    }

    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers)
    {
        if (Kind == ThreadKind.Execution)
            modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) => info.Damage = Math.Max(info.Damage, target.statLife);
    }

    public override void AI()
    {
        age++;
        CrimsonSeamTailor boss = Owner;
        if (boss == null || (!boss.Fighting && !(boss.Phase == Act.Sever && Kind == ThreadKind.Execution)))
        {
            Projectile.Kill();
            return;
        }
        if (Kind == ThreadKind.Execution)
        {
            CooldownSlot = ImmunityCooldownID.Bosses;
            if (age > 5)
                Projectile.Kill();
            return;
        }
        if (Main.netMode != NetmodeID.Server && age <= 3 && Projectile.localAI[0] == 0 &&
            Kind is ThreadKind.Needle or ThreadKind.Shuttle)
        {
            Projectile.localAI[0] = 1;
            var sound = Kind == ThreadKind.Shuttle ? SoundID.Item7 : SoundID.Item5;
            SoundEngine.PlaySound(sound with { Volume = 0.45f, Pitch = 0.4f, MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.IgnoreNew }, Projectile.Center);
        }
        if (Kind == ThreadKind.Shuttle && age == TailorRules.ThrowTicks)
            Projectile.velocity = Axis * TailorRules.ThrowStep(age);
        if (Kind == ThreadKind.Shuttle && age >= TailorRules.RecallTick)
        {
            float distance = Projectile.Distance(boss.NPC.Center);
            if (distance < 36)
            {
                Projectile.Kill();
                return;
            }
            Projectile.velocity = Projectile.DirectionTo(boss.NPC.Center) * Math.Min(distance, TailorRules.RecallSpeed);
        }
        if (!Line)
            return;
        if (Kind == ThreadKind.Spin && age <= TailorRules.SpinSweep)
            Projectile.velocity = Projectile.velocity.RotatedBy(0.034);
        if (age == Warning && Main.netMode != NetmodeID.MultiplayerClient &&
            boss.Woven && Kind == ThreadKind.Finisher)
        {
            for (int i = -4; i <= 4; i++)
            {
                Vector2 point = Projectile.Center + Axis * (155 * i);
                Vector2 drift = new Vector2(-Axis.Y, Axis.X) * TailorRules.StarSpeed;
                boss.Fire(ThreadKind.Star, point, drift);
                boss.Fire(ThreadKind.Star, point, -drift);
            }
        }
        if (Main.netMode != NetmodeID.Server)
        {
            if (age == Warning)
                SoundEngine.PlaySound(SoundID.Item71, Projectile.Center);
            if (!grazed && age >= Warning - 7 && age < Warning)
                Graze(Main.LocalPlayer);
        }
        if (age > Warning + 10)
            Projectile.Kill();
    }

    private void Graze(Player p)
    {
        Vector2 normal = new(-Axis.Y, Axis.X);
        Vector2 offset = p.Center - Projectile.Center;
        float edge = Math.Abs(Vector2.Dot(offset, normal)) -
            (Math.Abs(normal.X) * p.width + Math.Abs(normal.Y) * p.height) / 2;
        if (!TailorWorld.Alive(p) || p.velocity.LengthSquared() < 81 || edge < 10 || edge > 31 ||
            Math.Abs(Vector2.Dot(offset, Axis)) > Reach)
            return;
        grazed = true;
        TailorView.Protect(p, 18);
        SoundEngine.PlaySound(SoundID.Item4, p.Center);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Vector2 center = Projectile.Center - Main.screenPosition;
        SpriteBatch batch = Main.spriteBatch;
        if (Kind == ThreadKind.Spin)
        {
            if (Owner is { Fighting: true })
                new SpinThreadBrush(Type).Draw(center, Axis, Reach, new SpinThreadFrame(age, grazed));
            return false;
        }
        CrimsonSeamTailor boss = Owner;
        if (Kind == ThreadKind.Execution)
        {
            if (boss?.Phase == Act.Sever && TailorWorld.Alive(Main.LocalPlayer) &&
                Main.LocalPlayer.WithinRange(Projectile.Center, TailorRules.Radius))
                new CutThreadBrush(Type).Sever(Main.LocalPlayer.Center - Main.screenPosition, age);
            return false;
        }
        if (boss is not { Fighting: true }) return false;
        if (Line)
            new CutThreadBrush(Type).Draw(center, Axis, Reach, age - Warning, Kind == ThreadKind.Finisher);
        else if (Kind == ThreadKind.Star)
            TailorView.Star(batch, center, 14, Color.Gold);
        else
        {
            bool shuttle = Kind == ThreadKind.Shuttle;
            new CutThreadBrush(Type).Flight(center, Axis, age, shuttle, boss.NPC.Center - Main.screenPosition);
            Texture2D texture = shuttle ? TextureAssets.Item[ModContent.ItemType<CrimsonShuttle>()].Value
                : TextureAssets.Projectile[Type].Value;
            batch.Draw(texture, center, null, shuttle ? Color.White : Color.Pink,
                Axis.ToRotation(), texture.Size() / 2, 1f, SpriteEffects.None, 0);
        }
        return false;
    }
}
