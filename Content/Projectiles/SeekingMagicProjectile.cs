using System;
using System.IO;
using FracturedRefrain.Common.Hardmode;
using FracturedRefrain.Common.Hardmode.Arsenal;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

// ai[0] stores target slot + 1 (zero for none), ai[1] the age in ticks.
internal readonly struct SeekingMagicProjectile(Projectile shot, float speed, float radius, float turnDegrees)
{
    internal void Setup(int size, int lifetime, int hits = 1)
    {
        shot.width = shot.height = size;
        shot.friendly = shot.tileCollide = shot.ignoreWater = true;
        shot.DamageType = DamageClass.Magic;
        shot.timeLeft = lifetime;
        shot.penetrate = hits;
        shot.usesLocalNPCImmunity = true;
        shot.localNPCHitCooldown = -1;
    }

    internal static int Root(NPC npc) => npc.realLife >= 0 ? npc.realLife : npc.whoAmI;

    internal NPC Target => shot.ai[0] >= 1 && shot.ai[0] <= Main.maxNPCs ? Main.npc[(int)shot.ai[0] - 1] : null;

    internal bool Visible(NPC npc) => Collision.CanHitLine(shot.Center, 1, 1, npc.Center, 1, 1);

    private bool Eligible(NPC npc, float margin = 0f) => npc.CanBeChasedBy(shot) && npc.WithinRange(shot.Center, radius + margin)
        && (shot.ModProjectile is not SunseekerStar star || !star.HasHit(npc));

    // Only the owner searches. Prefer unclaimed enemies for chimes and the smallest aim error for the compass.
    internal NPC Acquire(float halfCone = 180f, bool favorAim = false, ChimeSpore[] volley = null, int avoid = -1)
    {
        Vector2 forward = shot.velocity.SafeNormalize(Vector2.UnitX);
        float minDot = MathF.Cos(MathHelper.ToRadians(halfCone));
        NPC best = null;
        (bool Claimed, float AimError, float Distance) bestScore = default;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!Eligible(npc)) continue;
            Vector2 delta = npc.Center - shot.Center;
            float dot = Vector2.Dot(forward, delta.SafeNormalize(forward));
            if (dot < minDot - .00001f) continue;
            bool claimed = Root(npc) == avoid;
            if (volley != null)
            {
                foreach (ChimeSpore other in volley)
                {
                    if (other != null && other.Projectile != shot && other.Claims(Root(npc)))
                    {
                        claimed = true;
                        break;
                    }
                }
            }
            var score = (claimed, favorAim ? -dot : 0f, delta.LengthSquared());
            if ((best != null && score.CompareTo(bestScore) >= 0) || !Visible(npc)) continue;
            best = npc;
            bestScore = score;
        }
        int next = best == null ? 0 : best.whoAmI + 1;
        // This cooldown only throttles the owner's search, including a failed mid-flight relock.
        if (best == null) shot.localAI[0] = shot.ai[1] + 8;
        if (shot.ai[0] != next)
        {
            shot.ai[0] = next;
            shot.netUpdate = true;
        }
        return best;
    }

    internal void Fly(int delay, float halfCone = 180f, bool favorAim = false, ChimeSpore[] volley = null, float lockMargin = 0f)
    {
        int age = (int)++shot.ai[1];
        if (age <= delay) return;

        NPC target = Target;
        if (shot.owner == Main.myPlayer && shot.owner < Main.maxPlayers)
        {
            bool lost = shot.ai[0] != 0 && (target == null || !Eligible(target, lockMargin) || !Visible(target));
            if (lost || (target == null && age >= shot.localAI[0]))
                target = Acquire(halfCone, favorAim, volley);
            if (lost && target == null)
                shot.velocity = shot.velocity.SafeNormalize(Vector2.UnitX) * speed;
        }
        if (target == null || !target.active) return;

        Vector2 delta = target.Center - shot.Center;
        float distance = delta.Length();
        if (distance < .001f) return;
        float heading = shot.velocity.ToRotation();
        float error = MathHelper.WrapAngle(delta.ToRotation() - heading);
        float step = MathHelper.ToRadians(turnDegrees);
        // Slow on tight turns so the line of sight rotates more slowly than the shot can turn.
        float limit = distance;
        if (MathF.Abs(error) > step)
            limit *= .75f * step / MathF.Sin(Math.Min(MathF.Abs(error), MathHelper.PiOver2));
        shot.velocity = (heading + Math.Clamp(error, -step, step)).ToRotationVector2() * Math.Clamp(limit, 1f, speed);
    }

    internal void Trail(Color color, float length, float diameter, bool flare = false)
    {
        if (Main.netMode == NetmodeID.Server) return;
        shot.rotation = shot.velocity.ToRotation();
        Vector2 tail = shot.Center - shot.velocity * Math.Min(length, shot.ai[1]);
        WeaponLight.Streak(tail, shot.Center, diameter * .48f, color, .72f);
        WeaponLight.Glow(shot.Center, diameter, color, .55f);
        if (flare) WeaponLight.Star(shot.Center, diameter * .86f, color, .9f, shot.rotation);
    }
}

public sealed class TidalMeteor : ModProjectile
{
    public override string LocalizationCategory => "SeekingMagic.Projectiles";

    private static readonly Color Sea = new(39, 190, 244);
    private static readonly Color Foam = new(145, 255, 233);
    // Outside the needle's angle range. The second current starts past the one steering window.
    private const int Undertow = 10;
    private bool Returning => Projectile.ai[2] == Undertow;
    private SeekingMagicProjectile Flight => Returning
        ? new(Projectile, 16f, 560f, 10f)
        : new(Projectile, 13f, 560f, 6f);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 12;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults() => Flight.Setup(12, 90);

    private float Course()
    {
        Vector2 aim = Main.MouseWorld - Main.player[Projectile.owner].MountedCenter;
        float offset = MathHelper.WrapAngle(aim.ToRotation() - Projectile.ai[2]);
        return Projectile.ai[2] + Math.Clamp(offset, -.70f, .70f);
    }

    public override void AI()
    {
        // One course correction per cast. The needle leads the current during the outward arc.
        if (!Returning && Projectile.ai[1] == 0)
            Projectile.ai[2] = Projectile.velocity.ToRotation();
        if (!Returning && Projectile.ai[1] == 8 && Projectile.owner == Main.myPlayer && Projectile.owner < Main.maxPlayers)
        {
            float launch = Projectile.ai[2];
            Projectile.ai[2] = Course();
            Projectile.velocity = Projectile.ai[2].ToRotationVector2() * 13;
            NPC target = Flight.Acquire(50, favorAim: true);
            if (target != null)
            {
                Vector2 toTarget = target.Center - Projectile.Center;
                float error = MathHelper.WrapAngle(toTarget.ToRotation() - Projectile.ai[2]);
                float bank = error < 0 ? .42f : -.42f;
                if (toTarget.LengthSquared() > 112 * 112)
                    Projectile.velocity = Projectile.velocity.RotatedBy(bank);
                float correction = MathF.Abs(Projectile.ai[2] - launch);
                float bearing = (target.Center - Main.player[Projectile.owner].MountedCenter).ToRotation();
                if (correction >= MathHelper.ToRadians(4) &&
                    MathF.Abs(MathHelper.WrapAngle(bearing - Projectile.ai[2])) <= MathHelper.ToRadians(9))
                {
                    Vector2 split = toTarget.SafeNormalize(Vector2.UnitX).RotatedBy(-bank * 1.65f);
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, split * 16,
                        Type, Math.Max(1, (int)MathF.Round(Projectile.damage * .55f)), Projectile.knockBack * .5f,
                        Projectile.owner, target.whoAmI + 1, 9, Undertow);
                }
            }
            Projectile.netUpdate = true;
        }
        Flight.Fly(8, 50, favorAim: true);
        if (Main.netMode != NetmodeID.Server && Projectile.ai[1] == (Returning ? 10 : 9) && Projectile.ai[0] > 0)
            SoundEngine.PlaySound(SoundID.Item21 with { Pitch = Returning ? .87f : .45f, Volume = .23f }, Projectile.Center);
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Vector2 head = Projectile.Center;
        for (int i = 1; i < Projectile.oldPos.Length; i += 2)
        {
            if (Projectile.oldPos[i] == Vector2.Zero) break;
            Vector2 tail = Projectile.oldPos[i] + Projectile.Size * .5f;
            if (Vector2.DistanceSquared(head, tail) > 64 * 64) break;
            float fade = 1 - i / 12f;
            Vector2 crest = (head - tail).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2)
                * (5 * MathF.Sin(i * .65f - Projectile.ai[1] * .35f));
            WeaponLight.Beam(tail, head, (Returning ? 21 : 29) * fade, Returning ? Foam : Sea, .68f * fade);
            WeaponLight.Streak(tail + crest, head + crest, 12, Returning ? Color.LightGoldenrodYellow : Foam, .6f * fade);
            head = tail;
        }
        if (Returning)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            WeaponLight.Glow(Projectile.Center, 39, Foam, .64f);
            WeaponLight.Star(Projectile.Center, 32, Color.LightGoldenrodYellow, .93f, Projectile.rotation);
            float spread = 13 + 5 * MathF.Sin(Projectile.ai[1] * .54f);
            for (int side = -1; side <= 1; side += 2)
                WeaponLight.Streak(Projectile.Center - dir * 29 + dir.RotatedBy(MathHelper.PiOver2) * (side * spread),
                    Projectile.Center, 13, Foam, .86f);
            return false;
        }
        NPC target = Flight.Target;
        Vector2 bearing = target != null && target.active ? (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX)
            : Projectile.ai[2].ToRotationVector2();
        if (Projectile.ai[1] <= 8 && Projectile.owner == Main.myPlayer && Projectile.owner < Main.maxPlayers)
            bearing = Course().ToRotationVector2();
        Vector2 tip = Projectile.Center + bearing * 27;
        WeaponLight.Glow(Projectile.Center, 48, Sea, .58f);
        WeaponLight.Streak(Projectile.Center - bearing * 9, tip, 14, Foam, .9f);
        WeaponLight.Star(tip, 18, Color.LightGoldenrodYellow, .88f, bearing.ToRotation());
        if (Projectile.ai[1] >= 9 && Projectile.ai[1] < 17)
            WeaponLight.Ring(Projectile.Center, 14 + (Projectile.ai[1] - 9) * 6, Foam,
                (17 - Projectile.ai[1]) * .06f, .44f, Projectile.rotation + MathHelper.PiOver2);
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server) return;
        for (int i = 0; i < 5; i++)
            Dust.NewDustPerfect(Projectile.Center, DustID.IceTorch, Projectile.velocity.RotatedBy(i - 2) * .22f).noGravity = true;
    }
}

public sealed class ChimeSpore : ModProjectile
{
    public override string LocalizationCategory => "SeekingMagic.Projectiles";

    // ai[2]: 0..2 seed, 3..5 attached flower, 6..8 daughter. Each family keeps its color.
    private bool Planted => Projectile.ai[2] is >= 3 and < 6;
    private bool Daughter => Projectile.ai[2] >= 6;
    private bool Owner => Projectile.owner == Main.myPlayer && Projectile.owner < Main.maxPlayers;
    private SeekingMagicProjectile Flight => new(Projectile, 10f, Daughter ? 320f : 480f, Daughter ? 15f : 9f);
    // Only the shooter needs these three references for distributing locks. Clients receive the resulting ai[0].
    private ChimeSpore[] volley;
    private uint hostLife;

    public override void OnSpawn(IEntitySource source)
    {
        if (Planted && Owner && Flight.Target is NPC host)
            hostLife = host.GetGlobalNPC<AncientVenom>().Life;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        if (Planted) writer.Write(hostLife);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        if (Planted) hostLife = reader.ReadUInt32();
    }

    internal static void Fire(Player player, IEntitySource source, Vector2 position, Vector2 velocity,
        int type, int damage, float knockback)
    {
        var spores = new ChimeSpore[3];
        for (int i = 0; i < spores.Length; i++)
        {
            Vector2 direction = velocity.RotatedBy(MathHelper.ToRadians(24f * (i - 1)));
            int index = Projectile.NewProjectile(source, position, direction, type, damage, knockback, player.whoAmI, 0, 0, i);
            if (index >= Main.maxProjectiles || Main.projectile[index].ModProjectile is not ChimeSpore spore) continue;
            spores[i] = spore;
            spore.volley = spores;
            spore.Flight.Acquire(volley: spores);
        }
    }

    internal bool Claims(int root)
    {
        if (!Projectile.active || Projectile.ModProjectile != this) return false;
        int slot = (int)Projectile.ai[0] - 1;
        return (uint)slot < Main.maxNPCs && SeekingMagicProjectile.Root(Main.npc[slot]) == root;
    }

    private Color Tint => ((int)Projectile.ai[2] % 3) switch
    {
        0 => new Color(242, 255, 113),
        1 => new Color(121, 255, 173),
        _ => new Color(255, 121, 213)
    };

    public override void SetDefaults() => Flight.Setup(12, 100);
    public override bool ShouldUpdatePosition() => !Planted;
    public override bool? CanDamage() => Planted ? false : null;

    // A daughter born inside a large host must be able to leave it to reach another target.
    public override bool? CanHitNPC(NPC target) =>
        Daughter && Flight.Target is NPC locked && locked != target ? false : null;

    private float StemAngle => (Projectile.ai[2] - 4) * .92f +
        MathF.Sin(Projectile.ai[1] * .48f) * (.13f + Bloom * .27f);
    private float Bloom => Math.Clamp((Projectile.ai[1] - 10) / 10, 0, 1);
    private Vector2 Flower => Projectile.Center - Vector2.UnitY.RotatedBy(StemAngle) * (Math.Min(1, Projectile.ai[1] / 13) * 23);

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (!Daughter) modifiers.SourceDamage *= .75f;
        // A seed and its bloom share the original hit's defense cost, even
        // after penetration. Each portion still uses its own target's armor.
        modifiers.DefenseEffectiveness *= Daughter ? .25f : .75f;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Owner || Daughter || Planted) return;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), target.Center, Vector2.Zero, Type,
            Math.Max(1, (int)MathF.Round(Projectile.damage * .25f)), Projectile.knockBack * .5f,
            Projectile.owner, target.whoAmI + 1, 0, Projectile.ai[2] + 3);
    }

    public override void AI()
    {
        if (Planted)
        {
            Projectile.tileCollide = false;
            NPC host = Flight.Target;
            if (host != null && host.active && !host.friendly && host.life > 0 &&
                hostLife != 0 && host.GetGlobalNPC<AncientVenom>().Life == hostLife)
                Projectile.Center = host.Center;
            else if (Owner && Projectile.ai[0] != 0)
            {
                Projectile.ai[0] = 0;
                Projectile.netUpdate = true;
            }
            if (++Projectile.ai[1] == 20)
            {
                if (Main.netMode != NetmodeID.Server)
                    SoundEngine.PlaySound(SoundID.Item35 with { Volume = .28f, Pitch = (Projectile.ai[2] - 4) * .22f }, Projectile.Center);
                if (Owner)
                {
                    int avoid = Projectile.ai[0] == 0 ? -1 : SeekingMagicProjectile.Root(host);
                    Vector2 start = Flower;
                    if (!Collision.CanHitLine(Projectile.Center, 1, 1, start, 1, 1) ||
                        Collision.SolidCollision(start - new Vector2(6), 12, 12))
                        start = Projectile.Center;
                    Vector2 direction = Vector2.UnitY.RotatedBy(StemAngle) * -10;
                    int index = Projectile.NewProjectile(Projectile.GetSource_FromThis(), start, direction,
                        Type, Projectile.damage, Projectile.knockBack, Projectile.owner, 0, 0, Projectile.ai[2] + 3);
                    if (index < Main.maxProjectiles && Main.projectile[index].ModProjectile is ChimeSpore child)
                    {
                        NPC next = child.Flight.Acquire(avoid: avoid);
                        if (next != null)
                            child.Projectile.velocity = (next.Center - start).SafeNormalize(-Vector2.UnitY) * 10;
                    }
                }
            }
            if (Projectile.ai[1] > 28) Projectile.Kill();
            return;
        }
        if (Projectile.ai[1] == 0 && Projectile.ai[0] != 0 && Owner)
            Projectile.netUpdate = true;
        Flight.Fly(0, volley: volley, lockMargin: 64f);
    }

    public override Color? GetAlpha(Color lightColor) => Tint;
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (!Planted)
        {
            Flight.Trail(Tint, 2.5f, Daughter ? 28 : 38);
            return true;
        }
        float age = Projectile.ai[1];
        float grow = Math.Min(1, age / 13);
        float open = Bloom;
        float fade = Math.Clamp((28 - age) / 8, 0, 1);
        float angle = StemAngle;
        Vector2 core = Flower;
        WeaponLight.Beam(Projectile.Center, core, 9, Color.LightGreen, .85f * fade);
        WeaponLight.Glow(core, 33 + open * 18, Tint, .55f * fade);
        Texture2D petal = TextureAssets.Projectile[Type].Value;
        for (int i = 0; i < 5; i++)
        {
            float turn = angle + i * MathHelper.TwoPi / 5;
            Main.EntitySpriteDraw(petal, core - Main.screenPosition + turn.ToRotationVector2() * (open * 9),
                null, Tint * (.83f * fade), turn, petal.Size() * .5f, new Vector2(.86f, .46f) * grow, SpriteEffects.None);
        }
        WeaponLight.Star(core, 16 + 25 * open, Color.White, fade, angle);
        if (age >= 20) WeaponLight.Ring(core, 18 + (age - 20) * 6, Tint, .7f * fade, .66f, angle);
        return false;
    }
}

public sealed class SunseekerStar : ModProjectile
{
    public override string LocalizationCategory => "SeekingMagic.Projectiles";

    // A free star finds the subject. Each exposure then holds its world position until the ray has faded.
    private short first = -1, second = -1;
    private uint subjectLife;
    private bool struck;
    private Vector2 contact;
    private bool Owner => Projectile.owner == Main.myPlayer && Projectile.owner < Main.maxPlayers;
    private int Exposure => (int)Projectile.ai[2];
    private const int Afterimage = 4;
    private int Delay => Exposure switch { 1 => 12, Afterimage => 18, _ => 5 };
    private ref float Age => ref Projectile.ai[1];
    private SeekingMagicProjectile Flight => new(Projectile, 19f, Exposure == 0 ? 720f : 360f, 4f);
    private static readonly Color Sun = new(255, 173, 51);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 480;
    public override void SetDefaults() => Flight.Setup(16, 90, -1);
    public override void OnSpawn(IEntitySource source)
    {
        if (Owner && Exposure == Afterimage && Flight.Target is NPC original)
            subjectLife = original.GetGlobalNPC<AncientVenom>().Life;
    }
    public override bool ShouldUpdatePosition() => Exposure == 0;
    public override bool? CanDamage() => Exposure == 0 || Age != Delay || struck ? false : null;

    internal bool HasHit(NPC target)
    {
        int root = SeekingMagicProjectile.Root(target);
        return root == first || root == second;
    }

    public override bool? CanHitNPC(NPC target) =>
        !Projectile.active || struck || target != Flight.Target || subjectLife == 0 ||
        target.GetGlobalNPC<AncientVenom>().Life != subjectLife || HasHit(target) ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float point = 0;
        return projHitbox.Intersects(targetHitbox) ||
            Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center, Projectile.Center + Projectile.velocity, 12, ref point);
    }

    public override void AI()
    {
        if (Exposure == 0)
        {
            if (Owner && Age >= Projectile.localAI[0] && Flight.Acquire(55, favorAim: true) is NPC subject)
            {
                Projectile.Center = subject.Center;
                subjectLife = subject.GetGlobalNPC<AncientVenom>().Life;
                Projectile.ai[2] = 1;
                Age = 0;
                Projectile.tileCollide = false;
                Projectile.netUpdate = true;
            }
            else if (++Age > 42 && Owner) Projectile.Kill();
            return;
        }
        Projectile.tileCollide = false;
        Age++;
        if (Age == Delay && Owner)
        {
            NPC subject = Flight.Target;
            if (subject == null || subjectLife == 0 || subject.GetGlobalNPC<AncientVenom>().Life != subjectLife ||
                !subject.CanBeChasedBy(Projectile) || !subject.WithinRange(Projectile.Center, 360)
                || !Flight.Visible(subject) || HasHit(subject))
            {
                Projectile.Kill();
                return;
            }
            Vector2 ray = subject.Center - Projectile.Center;
            // A stationary subject still gets a visible shaft through the recorded point.
            Vector2 extension = ray.SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX)) * 46;
            if (Collision.CanHitLine(subject.Center, 1, 1, subject.Center + extension, 1, 1))
                ray += extension;
            Projectile.velocity = ray;
            Projectile.netUpdate = true;
        }

        if (Main.netMode != NetmodeID.Server)
        {
            if (Age == 1)
                SoundEngine.PlaySound(SoundID.Item37 with { Volume = .32f, Pitch = .25f }, Projectile.Center);
            if (Age == Delay)
                SoundEngine.PlaySound(SoundID.Item28 with { Volume = .36f, Pitch = Exposure * .15f }, Projectile.Center);
        }
        if (!Owner || Age < Delay + 6) return;
        if (!struck || Exposure >= 3)
        {
            Projectile.Kill();
            return;
        }

        // Reflect from the contact recorded at impact, even when the previous enemy has moved or died.
        Projectile.Center = contact;
        NPC next = Flight.Acquire();
        if (next == null)
        {
            Projectile.Kill();
            return;
        }
        Projectile.damage = Math.Max(1, (int)MathF.Round(Projectile.damage * .65f));
        Projectile.ai[2]++;
        Age = 0;
        struck = false;
        subjectLife = next.GetGlobalNPC<AncientVenom>().Life;
        Projectile.velocity = next.Center - Projectile.Center;
        Projectile.netUpdate = true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Owner) return;
        struck = true;
        contact = target.Center;
        if (Exposure == 1)
        {
            first = (short)SeekingMagicProjectile.Root(target);
            // Keep the original exposure independent from reflections. A missed print cannot bounce.
            if (target.active && target.life > 0 && target.GetGlobalNPC<AncientVenom>().Life == subjectLife)
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), contact,
                    Projectile.velocity.SafeNormalize(Vector2.UnitX), Type,
                    Math.Max(1, (int)MathF.Round(Projectile.damage * .8f)), Projectile.knockBack * .5f,
                    Projectile.owner, target.whoAmI + 1, 0, Afterimage);
        }
        else if (Exposure == 2) second = (short)SeekingMagicProjectile.Root(target);
        Projectile.netUpdate = true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(first);
        writer.Write(second);
        writer.Write(struck);
        writer.WriteVector2(contact);
        writer.Write(subjectLife);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        first = reader.ReadInt16();
        second = reader.ReadInt16();
        struck = reader.ReadBoolean();
        contact = reader.ReadVector2();
        subjectLife = reader.ReadUInt32();
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Exposure == 0)
        {
            Flight.Trail(Sun, 4, 48, flare: true);
            return true;
        }

        Vector2 origin = Projectile.Center;
        float progress = Math.Min(1, Age / Delay);
        float fade = Math.Clamp(1 - (Age - Delay) / 6, 0, 1);
        float turn = Projectile.velocity.ToRotation();
        if (Exposure == Afterimage)
        {
            // Two shutter blades close on the recorded point before the second beam burns through.
            Color print = Color.Lerp(new Color(129, 94, 220), Color.Gold, progress);
            float width = 5 + 27 * (1 - progress * progress);
            Vector2 shutter = (turn + .69f).ToRotationVector2();
            for (int s = -1; s <= 1; s += 2)
            {
                Vector2 edge = origin + shutter.RotatedBy(MathHelper.PiOver2) * (width * s);
                WeaponLight.Streak(edge - shutter * (s * 25), edge + shutter * (s * 14), 13, print, .82f * fade);
                WeaponLight.Star(edge + shutter * (s * 14), 19, Color.LightYellow, .65f * fade, turn);
            }
            WeaponLight.Glow(origin, 39 + progress * 18, print, .56f * fade);
            if (Age < Delay)
            {
                NPC original = Flight.Target;
                if (original != null && original.active && original.WithinRange(origin, 360) && Flight.Visible(original))
                    WeaponLight.Streak(origin, original.Center, 12, print, .54f * progress);
            }
            else
            {
                Vector2 tip = origin + Projectile.velocity;
                WeaponLight.Beam(origin, tip, 25, print, .87f * fade);
                WeaponLight.Streak(origin, tip, 10, Color.LightYellow, .98f * fade);
                WeaponLight.Star(tip, 61, Color.LightYellow, .92f * fade, turn + MathHelper.PiOver4);
            }
            return false;
        }
        WeaponLight.Glow(origin, 42 + 39 * progress, Sun, .62f * fade);
        WeaponLight.Ring(origin, 78 - progress * 55, Sun, .53f * fade, .72f, turn);
        WeaponLight.Star(origin, 30 + progress * 45, Color.LightYellow, .93f * fade, progress * 1.57f);
        if (Age < Delay)
        {
            NPC subject = Flight.Target;
            if (subject != null && subject.active && subject.WithinRange(origin, 360) && Flight.Visible(subject))
                WeaponLight.Beam(origin, subject.Center, 9, Sun, .34f * progress);
        }
        else
        {
            Vector2 end = origin + Projectile.velocity;
            WeaponLight.Beam(origin, end, 36, Sun, .89f * fade);
            WeaponLight.Streak(origin, end, 13, Color.White, fade);
            WeaponLight.Star(end, 49, Color.LightYellow, fade, turn);
        }
        Projectile.rotation = turn + progress * MathHelper.PiOver2;
        return Age < Delay;
    }
}
