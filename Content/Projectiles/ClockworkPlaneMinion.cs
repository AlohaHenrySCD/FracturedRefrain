using System;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.DrawLayers.StarterWeaponVfx;

namespace FracturedRefrain.Content.Projectiles;

public sealed class ClockworkPlaneMinion : ModProjectile
{
    private const int Period = 27;
    private const int Stagger = 7;
    private const int Approach = 12;
    private const int PassEnd = Approach + 12;
    private const float Range = 640f;
    private ref float Tick => ref Projectile.ai[0];
    private ref float Target => ref Projectile.ai[1]; // NPC index + 1, zero when returning or idle
    private ref float Course => ref Projectile.ai[2]; // signed heading, magnitude 2 for a low pass
    private bool Local => Projectile.owner == Main.myPlayer;
    private static Asset<Texture2D> rotor;
    private float rotorAngle;

    public override void Unload() => rotor = null;

    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 24;
        Projectile.minion = Projectile.friendly = Projectile.netImportant = true;
        Projectile.minionSlots = 1;
        Projectile.DamageType = DamageClass.Summon;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanCutTiles() => false;
    public override bool MinionContactDamage() => true;
    private bool OnPass => Target != 0 && Tick > Approach && Tick <= PassEnd;
    public override bool? CanDamage() => OnPass ? null : false;

    // Segments sharing a health pool also share a hit for this pass.
    public override bool? CanHitNPC(NPC target) =>
        (uint)target.realLife < Main.maxNPCs && Projectile.localNPCImmunity[target.realLife] != 0 ? false : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if ((uint)target.realLife < Main.maxNPCs)
            Projectile.localNPCImmunity[target.realLife] = -1;
        if (Main.netMode != NetmodeID.Server)
            Hit(target.Hitbox.ClosestPointInRect(Projectile.Center), Projectile.velocity.ToRotation(),
                new Color(255, 210, 122, 155));
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || Local && !owner.HasBuff<ClockworkPlaneBuff>())
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 3;

        Vector2 home = Formation(owner, out Projectile previous);
        if (Tick > 0 && ++Tick > Period)
            Tick = 0;
        if (Local && !Projectile.WithinRange(owner.Center, 1600f))
        {
            Projectile.Center = home;
            Projectile.velocity = Vector2.Zero;
            ReturnHome();
        }
        else if (Local && Tick == 0 && (previous == null || ReadyAfter(previous)))
        {
            NPC target = FindTarget(owner);
            if (target != null)
                StartRun(target, previous);
        }

        if (Target != 0 && Tick <= Approach + 1)
            ApproachTarget(owner);
        if (Target != 0 && Tick > PassEnd)
            ReturnHome();
        if (Target == 0)
        {
            Vector2 desired = Limit((home - Projectile.Center) * .18f, 24f);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, .32f);
        }

        if (Main.netMode != NetmodeID.Server)
        {
            Vector2 v = Projectile.velocity;
            Projectile.spriteDirection = Math.Abs(v.X) < .5f ? owner.direction : Math.Sign(v.X);
            Projectile.rotation = MathF.Atan2(v.Y, Math.Abs(v.X) + 3f) * Projectile.spriteDirection;
            rotorAngle = (rotorAngle + 0.24f + Math.Min(0.46f, v.Length() * 0.02f)) % MathHelper.TwoPi;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        Texture2D body = TextureAssets.Projectile[Type].Value;
        Texture2D blade = (rotor ??= ModContent.Request<Texture2D>(Texture + "_Rotor")).Value;
        Vector2 center = Projectile.Center - Main.screenPosition;
        int facing = Projectile.spriteDirection < 0 ? -1 : 1;
        SpriteEffects flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float scale = 0.85f * Projectile.scale;
        Vector2 hub = Projectile.Center + new Vector2(20 * facing, 2).RotatedBy(Projectile.rotation) * scale;
        float visibility = Visibility(Projectile);
        if (OnPass)
        {
            // No position history: turns, aborted approaches and recalls cannot leave a connecting stripe.
            float span = Math.Min(54f, (Tick - Approach) * 18f);
            Vector2 forward = Projectile.velocity.SafeNormalize(Vector2.UnitX * facing);
            Vector2 normal = new(-forward.Y, forward.X);
            float heading = forward.ToRotation();
            Color wake = Course < 0 ? new Color(176, 195, 255, 128) : new Color(127, 236, 248, 128);
            for (int wing = -1; wing <= 1; wing += 2)
            {
                Vector2 tip = Projectile.Center - forward * 8f + normal * (wing * 9f);
                Streak(tip, heading, span, 13, wake * (.77f * visibility));
                Streak(tip - forward * (span * .22f), heading, span * .76f, 6, Color.AliceBlue * (.67f * visibility));
            }
            lightColor = Color.Lerp(lightColor, Color.White, .58f);
        }

        Main.EntitySpriteDraw(body, center, null, lightColor, Projectile.rotation, body.Size() / 2, scale, flip);

        if (Target != 0 && Tick > Approach - 4 && Tick <= PassEnd)
        {
            float charge = OnPass ? .68f : (Tick - Approach + 4) * .18f;
            Glint(hub, Projectile.rotation + MathHelper.PiOver2,
                OnPass ? 66 : 42, 29, new Color(255, 204, 101, 115) * (charge * visibility));
        }
        // Project the spinning blade onto a narrow ellipse around the brass nose.
        Vector2 axis = new(facing * 0.21f * MathF.Sin(rotorAngle), MathF.Cos(rotorAngle));
        float angle = Projectile.rotation + MathF.Atan2(-axis.X, axis.Y);
        Main.EntitySpriteDraw(blade, hub - Main.screenPosition, null, lightColor, angle, blade.Size() / 2,
            new Vector2(0.8f, axis.Length()) * scale, SpriteEffects.None);
        return false;
    }

    private Vector2 Formation(Player owner, out Projectile previous)
    {
        // identity is common to all peers. Other minion types never leave gaps in the V.
        int index = 0;
        previous = null;
        foreach (Projectile plane in Main.ActiveProjectiles)
        {
            if (plane.type != Type || plane.owner != Projectile.owner || plane.identity >= Projectile.identity)
                continue;
            index++;
            if (previous == null || plane.identity > previous.identity)
                previous = plane;
        }
        int row = (index + 1) / 2;
        int side = index % 2 == 1 ? -1 : 1;
        return owner.Center + new Vector2(side * row * 40, -96 + row * 20);
    }

    // The earlier projectile slot has already advanced its clock this update.
    private bool ReadyAfter(Projectile previous) =>
        previous.ai[0] == Stagger + (previous.whoAmI < Projectile.whoAmI ? 1 : 0);

    private NPC FindTarget(Player owner)
    {
        NPC marked = Projectile.OwnerMinionAttackTargetNPC;
        if (marked != null && marked.CanBeChasedBy(Projectile) && marked.WithinRange(owner.Center, Range))
            return marked;

        NPC closest = null;
        float distance = Range * Range;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            float d = npc.DistanceSQ(owner.Center);
            if (d >= distance || !npc.CanBeChasedBy(Projectile) ||
                !Collision.CanHitLine(owner.position, owner.width, owner.height, npc.position, npc.width, npc.height))
                continue;
            closest = npc;
            distance = d;
        }
        return closest;
    }

    private void StartRun(NPC target, Projectile previous)
    {
        int heading = previous != null && previous.ai[2] != 0
            ? -Math.Sign(previous.ai[2]) : target.Center.X < Projectile.Center.X ? -1 : 1;
        Vector2 entry = target.Center + new Vector2(-heading * 96, -66);
        bool clear = Collision.CanHitLine(target.Center, 1, 1, entry, 1, 1);
        Course = clear ? heading : 2 * heading;
        Tick = 1;
        Target = target.whoAmI + 1;
        Projectile.netUpdate = true;
    }

    private void ApproachTarget(Player owner)
    {
        int index = (int)Target - 1;
        if ((uint)index >= Main.maxNPCs || !Main.npc[index].CanBeChasedBy(Projectile) ||
            !Main.npc[index].WithinRange(owner.Center, Range + 160f))
        {
            if (Local)
                ReturnHome();
            return;
        }

        NPC npc = Main.npc[index];
        int heading = Course < 0 ? -1 : 1;
        bool low = Math.Abs(Course) == 2;
        if (Tick <= Approach)
        {
            Vector2 entry = npc.Center + new Vector2(-heading * 96, low ? 0 : -66);
            Projectile.velocity = Limit((entry - Projectile.Center) / (Approach + 1 - Tick), 58f);
            return;
        }

        // Commit to a straight pass. Do not turn around on contact or chase a reused NPC slot.
        Array.Clear(Projectile.localNPCImmunity);
        Vector2 forward = new(heading, 0);
        Vector2 aim = npc.Center + Limit(npc.velocity * 5, 64f) - Projectile.Center;
        Projectile.velocity = (low ? forward : aim.SafeNormalize(forward)) * 22f;
        if (Local)
            Projectile.netUpdate = true;
    }

    private void ReturnHome()
    {
        Target = Course = 0;
        if (Local)
            Projectile.netUpdate = true;
    }

    private static Vector2 Limit(Vector2 v, float speed) =>
        v.LengthSquared() > speed * speed ? Vector2.Normalize(v) * speed : v;
}
