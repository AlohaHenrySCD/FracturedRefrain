using System;
using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Engineer;

public abstract class FactoryHazard : ModProjectile
{
    public override string LocalizationCategory => "Engineer.Projectiles";
    public override string Texture => "FracturedRefrain/Common/Hardmode/Engineer/LiveRail";
    protected virtual int Warning => 0;
    protected abstract int Duration { get; }
    protected int Age => (int)Projectile.ai[2];
    protected ChiefEngineer Parent => ChiefEngineer.Resolve((int)Projectile.ai[0], (int)Projectile.ai[1]);
    internal bool BelongsTo(ChiefEngineer boss) =>
        EngineerCycle.Owns(boss.NPC.whoAmI, boss.Encounter, Projectile.ai[0], Projectile.ai[1]);
    protected virtual bool Valid => Parent is { Running: true };
    protected bool Live => Age > Warning && Age <= Duration;
    protected Vector2 Center => Projectile.Center;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.hostile = Projectile.netImportant = Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Duration + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Live && Valid ? null : false;

    public override void AI()
    {
        ++Projectile.ai[2];
        if (Age > Duration || (!Valid && Main.netMode != NetmodeID.MultiplayerClient))
        {
            Projectile.Kill();
            return;
        }
        if (Warning > 0 && Age == Warning + 1)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) Projectile.netUpdate = true;
            if (Main.netMode != NetmodeID.Server) FireSound();
        }
    }

    protected virtual void FireSound() => SoundEngine.PlaySound(SoundID.Item33, Center);

    protected static bool Hit(Rectangle box, Vector2 from, Vector2 to, float width)
    {
        float distance = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), from, to, width, ref distance);
    }

    protected void Beam(Vector2 from, Vector2 to, float width, Color color)
    {
        FoundryBrush brush = new(Type);
        brush.Conduit(from - Main.screenPosition, to - Main.screenPosition, width, color, Age, Warning);
    }

    protected abstract void Draw();
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && Age <= Duration && Valid) Draw();
        return false;
    }
}

public sealed class FurnaceRivet : FactoryHazard
{
    protected override int Warning => FoundrySalvo.Warning;
    protected override int Duration => FoundrySalvo.Duration;
    private Round Kind => FoundrySalvo.FromSpeed(Projectile.velocity.Length());

    protected override void FireSound()
    {
        var sound = Kind switch
        {
            Round.Steel => SoundID.Item40,
            Round.Prism => SoundID.Item33,
            Round.SlagCW or Round.SlagCCW => SoundID.Item20,
            _ => SoundID.Item14
        };
        SoundEngine.PlaySound(sound with { Volume = .46f, MaxInstances = 1,
            SoundLimitBehavior = SoundLimitBehavior.IgnoreNew }, Center);
    }

    private Vector2 Offset(int age)
    {
        var (radius, bend) = FoundrySalvo.Path(Kind, age);
        return (Projectile.velocity.ToRotation() + bend).ToRotationVector2() * radius;
    }

    public override void AI()
    {
        base.AI();
        // Advance from the synced position. Never restart a curve on packet receipt.
        if (Projectile.active) Projectile.position += Offset(Age) - Offset(Age - 1);
    }

    protected override void Draw()
    {
        Vector2 center = Center - Main.screenPosition;
        if (!FoundryBrush.Visible(center, Live ? 160 : 620)) return;
        FoundryBrush brush = new(Type);
        Vector2 origin = center - Offset(Age);
        if (!Live)
        {
            // Fixed dashed sights sample the actual future path. The orange
            // pressure pulse advances along it without changing the aim.
            int step = Kind is Round.ForgeLeft or Round.ForgeRight or Round.Prism ? 5 : 6;
            for (int i = 0; i < 8; i++)
            {
                int tick = Warning + i * step;
                Vector2 from = origin + Offset(tick), to = origin + Offset(tick + 2);
                float pulse = Math.Max(0, 1 - Math.Abs(i - 7f * Age / Warning));
                brush.Sight(from, to, pulse);
            }
            return;
        }

        Vector2 previous = center;
        for (int i = 1; i <= 5; ++i)
        {
            Vector2 back = origin + Offset(Age - i * 2);
            brush.Wake(back, previous, Kind, Age, i);
            previous = back;
        }
        brush.Head(center, (center - (origin + Offset(Age - 1))).ToRotation(), Kind, Age);
    }
}

public sealed class LiveRail : FactoryHazard
{
    protected override int Warning => 60;
    protected override int Duration => Warning + 24;
    private Vector2 At(int offset) => Center + Projectile.velocity * offset;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Hit(targetHitbox, At(-FoundrySalvo.RailReach), At(-FoundrySalvo.RailGap), 18) ||
        Hit(targetHitbox, At(FoundrySalvo.RailGap), At(FoundrySalvo.RailReach), 18);

    protected override void Draw()
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 end = At(FoundrySalvo.RailGap * side);
            Beam(end, At(FoundrySalvo.RailReach * side), 18, Color.DeepSkyBlue);
            new FoundryBrush(Type).Stop(end - Main.screenPosition, Projectile.velocity * side, Age);
        }
    }
}

public sealed class ArcNet : FactoryHazard
{
    protected override int Warning => 36;
    protected override int Duration => 57;
    private NPC Bee(int index) => Parent?.Find(Unit.Bee, index)?.NPC;
    protected override bool Valid => base.Valid && !Parent.Stunned && Bee(0) != null && Bee(1) != null;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Valid && Hit(targetHitbox, Bee(0).Center, Bee(1).Center, 12);
    protected override void Draw() => Beam(Bee(0).Center, Bee(1).Center, 12, Color.Cyan);
}

public sealed class DropHammer : FactoryHazard
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Engineer/ImpactWave";
    protected override int Duration => 90;
    private Vector2 Wave(int side, int layer) =>
        Center + new Vector2(side * (Age - layer * 18) * 13 * BossPace.Speed, -16 - layer * 84);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int layer = 0; layer < 2; layer++)
        for (int side = -1; side <= 1; side += 2)
            if (Age > layer * 18 && Utils.CenteredRectangle(Wave(side, layer), new Vector2(52, 32)).Intersects(targetHitbox))
                return true;
        return false;
    }

    protected override void Draw()
    {
        for (int layer = 0; layer < 2; layer++)
        for (int side = -1; side <= 1; side += 2)
        {
            if (Age <= layer * 18) continue;
            Vector2 center = Wave(side, layer) - Main.screenPosition;
            FoundryBrush.Impact(Type, center, side, Age - layer * 18);
        }
    }
}

public sealed class FurnaceCross : FactoryHazard
{
    protected override int Warning => 48;
    protected override int Duration => 192;
    private Vector2 Axis(int i) =>
        (EngineerCycle.CrossAngle(Age, Main.masterMode) + i * MathHelper.PiOver2).ToRotationVector2();

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        for (int i = 0; i < 4; i++)
        {
            Vector2 axis = Axis(i);
            if (Hit(targetHitbox, Center + axis * FoundrySalvo.CrossHub,
                Center + axis * FoundrySalvo.CrossReach, 16)) return true;
        }
        return false;
    }

    public override void AI()
    {
        base.AI();
        if (Main.masterMode && Age == EngineerCycle.Reversal - EngineerCycle.ReverseWarning &&
            Main.netMode != NetmodeID.Server) SoundEngine.PlaySound(SoundID.Item37, Center);
    }

    protected override void Draw()
    {
        bool reverse = EngineerCycle.WarnReverse(Age, Main.masterMode);
        FurnaceCrossBrush brush = new(Type, Age, Live, reverse);
        for (int i = 0; i < 4; i++)
            brush.DrawArm(Center - Main.screenPosition, Axis(i), i);
    }
}

public sealed class MaintenanceFence : FactoryHazard
{
    protected override int Duration => 360000;
    protected override int Warning => EngineerCycle.FenceWarmup;
    private const int Half = EngineerCycle.FenceHalfWidth;
    private readonly int[] outside = new int[Main.maxPlayers];

    public override void AI()
    {
        base.AI();
        if (!Projectile.active) return;
        foreach (Player player in Main.ActivePlayers)
        {
            int id = player.whoAmI;
            outside[id] = EngineerCycle.OutsideTicks(outside[id], Live,
                !player.dead && !player.ghost && player.WithinRange(Center, 2600), player.Center.X - Center.X);
        }
    }

    public override bool CanHitPlayer(Player target) => EngineerCycle.FenceHits(outside[target.whoAmI]);
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Math.Abs(targetHitbox.Center.X - Center.X) > Half;

    protected override void Draw()
    {
        float height = 2600 * Math.Min(1, Age / (float)Warning);
        FoundryBrush brush = new(Type);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 wall = Center + Vector2.UnitX * (side * Half);
            Beam(wall - Vector2.UnitY * height, wall + Vector2.UnitY * height, 14, Color.Cyan);
            for (int y = -2520; y <= 2520; y += 120)
            {
                if (Math.Abs(y) > height) continue;
                Vector2 tip = wall - Main.screenPosition + new Vector2(-side * 16, y);
                if (!FoundryBrush.Visible(tip, 36)) continue;
                for (int sign = -1; sign <= 1; sign += 2)
                    brush.Sight(tip + new Vector2(side * 28, sign * 18), tip, 1);
            }
        }
    }
}
