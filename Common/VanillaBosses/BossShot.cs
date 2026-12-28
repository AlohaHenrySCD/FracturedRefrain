using System;
using System.IO;
using FracturedRefrain.Common.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBosses;

// ai[0] is the source NPC slot, ai[1] is server age, ai[2] is attack-specific.
// One projectile owns both the warning and its hitbox, including for late joiners.
public abstract class BossShot : ModProjectile
{
    protected abstract int SourceType { get; }
    protected abstract int MasterDamage { get; }
    protected abstract Color Tint { get; }
    protected virtual int Size => 14;
    protected virtual int Warning => 30;
    protected virtual int Duration => 120;
    protected virtual int Preview => 24;
    protected Vector2 Origin { get; set; }
    protected Vector2 Aim => Projectile.velocity;
    protected NPC Source => Main.npc[(int)Projectile.ai[0]];
    private NPC spawningNpc;
    private ulong receivedAt;
    private int ServerAge => (int)Projectile.ai[1];
    private int Elapsed => Main.netMode == NetmodeID.MultiplayerClient ? (int)(Main.GameUpdateCount - receivedAt) : 0;
    // Bounds NPC motion and contact suppression even when the launch packet is late.
    protected int ElapsedAge => ServerAge + Elapsed;
    // Clients interpolate positions only. They cannot arm a warning before the launch packet.
    protected int Age => Main.netMode != NetmodeID.MultiplayerClient ? ServerAge :
        BossRules.DisplayAge(ServerAge, Elapsed, Warning, Duration);
    protected bool Live => BossRules.Live(Age, Warning, Duration);
    protected bool Valid => VanillaBossSystem.IsEnabled && (uint)Projectile.ai[0] < Main.maxNPCs &&
        Source.active && Source.life > 0 && Source.type == SourceType &&
        (Main.netMode == NetmodeID.MultiplayerClient || Source == spawningNpc) && EncounterActive;
    protected virtual bool EncounterActive => true;

    public sealed override string LocalizationCategory => "VanillaBosses.Projectiles";
    public sealed override string Texture => "Terraria/Images/Projectile_" + ProjectileID.WoodenArrowFriendly;
    public sealed override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;
    public sealed override void SetDefaults()
    {
        Projectile.width = Projectile.height = Size;
        Projectile.hostile = Projectile.netImportant = Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.timeLeft = Warning + Duration + 2;
    }

    internal static void Spawn<T>(NPC npc, Vector2 from, Vector2 velocity, float parameter = 0)
        where T : BossShot
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !VanillaBossSystem.IsEnabled)
            return;
        T shot = ModContent.GetInstance<T>();
        Projectile.NewProjectile(npc.GetSource_FromAI(), from, velocity, shot.Type,
            BossRules.RawDamage(shot.MasterDamage), 0, Main.myPlayer, npc.whoAmI, 0, parameter);
    }

    // NewProjectile sends SyncProjectile before returning to the caller.
    public sealed override void OnSpawn(IEntitySource source)
    {
        Origin = Projectile.Center;
        // Staggered attacks receive their delay in ai[2] after SetDefaults.
        Projectile.timeLeft = Warning + Duration + 2;
        if (source is EntitySource_Parent { Entity: NPC npc })
            spawningNpc = npc;
        CaptureSource();
    }

    protected virtual void CaptureSource() { }

    public sealed override void SendExtraAI(BinaryWriter writer) => writer.WriteVector2(Origin);
    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        Origin = reader.ReadVector2();
        receivedAt = Main.GameUpdateCount;
        Projectile.timeLeft = Math.Max(2, Warning + Duration + 2 - ServerAge);
        OnSync();
    }

    protected virtual void OnSync() { }

    public sealed override bool ShouldUpdatePosition() => false;
    public sealed override bool? CanDamage() => Valid && Live && MasterDamage > 0 ? null : false;

    public sealed override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers)
    {
        if (Projectile.hostile && !Projectile.friendly && MasterDamage > 0)
            modifiers.SourceDamage *= BossRules.ShotDamage;
    }

    public sealed override void AI()
    {
        bool valid = Valid;
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.ai[1]++;
            if (!valid || ServerAge > Warning + Duration)
            {
                Projectile.Kill();
                return;
            }
            if (ServerAge == Warning + 1)
            {
                OnLaunch();
                Projectile.netUpdate = true;
            }
        }
        if (valid)
            Projectile.Center = PositionAt(Math.Max(0, Age - Warning));
    }

    protected virtual void OnLaunch() { }

    // Sample the entire flight curve at the new speed, including its gravity and rotation.
    // AI, previews and late joins use the same path. Beams and NPC paths override PositionAt.
    protected virtual Vector2 PositionAt(int tick) => FlightAt(tick * BossPace.Speed);
    protected virtual Vector2 FlightAt(float tick) => Origin + Aim * tick;

    // Read the same interpolated clock and trajectory as AI, even on a delayed launch.
    internal int DrawAge => Age;
    internal int DrawWarning => Warning;
    internal int DrawPreview => Preview;
    internal int DrawSize => Size;
    internal bool DrawLive => Live;
    internal Vector2 DrawOrigin => Origin;
    internal Vector2 DrawAim => Aim;
    internal Vector2 DrawPosition(int tick) => PositionAt(tick);
    internal NPC DrawSource => Source;

    public sealed override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && Valid && Age <= Warning + Duration)
        {
            // Keep the original telegraph available while client assets are loading.
            if (!BossSilk.Ready || (!EarlyBossArt.TryDraw(this) && !LateBossArt.TryDraw(this)))
                Draw();
        }
        return false;
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        if (Main.netMode != NetmodeID.Server)
            BossSilk.Impact(this, target.Center, Tint);
    }

    protected virtual void Draw()
    {
        Vector2 center = Projectile.Center;
        if (!Live)
        {
            for (int i = 0; i < Preview; i += 4)
                Line(PositionAt(i), PositionAt(i + 2), 3, Tint * .9f);
            Ring(center, 6 + 12f * (Warning - Age) / Warning, 2, Tint);
            return;
        }
        Vector2 axis = (center - PositionAt(Age - Warning - 1)).SafeNormalize(Vector2.UnitY);
        Line(center - axis * Size, center + axis * Size * .5f, Size, Tint);
        Line(center - axis * Size * .6f, center + axis * Size * .4f, Size * .38f, Color.White);
    }

    protected static void Ring(Vector2 center, float radius, float width, Color color, float height = 1f)
    {
        Vector2 previous = center + Vector2.UnitX * radius;
        for (int i = 1; i <= 32; i++)
        {
            Vector2 next = center + (i * MathHelper.TwoPi / 32).ToRotationVector2() * new Vector2(radius, radius * height);
            Line(previous, next, width, color);
            previous = next;
        }
    }

    protected static void Line(Vector2 start, Vector2 end, float width, Color color)
    {
        Vector2 delta = end - start;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, start - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), color, delta.ToRotation(), new Vector2(0, .5f),
            new Vector2(delta.Length(), width), Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
    }
}
