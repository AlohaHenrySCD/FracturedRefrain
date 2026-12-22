using System;
using System.IO;
using FracturedRefrain.Content.Projectiles.SkyAi.Claude;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.Claude;

internal static class ClaudeArsenal
{
    internal const byte Needle = 0, Disc = 1, Weight = 2, Ribbon = 3, Seed = 4, Lance = 5;
    internal const int Count = 6, DeckSize = 4 * Count;
    internal const int DiscTurn = 28, SeedLock = 18, LanceCharge = 14, LanceLength = 112;
    internal readonly record struct Profile(int Size, int Lifetime, int Speed, int Frames, int MirrorDamage);

    internal static Profile Stats(int form) => form switch
    {
        Needle => new(8, 68, 30, 1, 24),
        Disc => new(30, 52, 17, 1, 30),
        Weight => new(36, 105, 15, 1, 36),
        Ribbon => new(14, 110, 17, 2, 26),
        Seed => new(22, 105, 8, 2, 28),
        Lance => new(16, 86, 26, 2, 34),
        _ => throw new ArgumentOutOfRangeException(nameof(form))
    };

    internal static int FriendlyType(byte form) => form switch
    {
        Needle => ModContent.ProjectileType<ClaudeNeedle>(),
        Disc => ModContent.ProjectileType<ClaudeDisc>(),
        Weight => ModContent.ProjectileType<ClaudeWeight>(),
        Ribbon => ModContent.ProjectileType<ClaudeRibbon>(),
        Seed => ModContent.ProjectileType<ClaudeSeed>(),
        Lance => ModContent.ProjectileType<ClaudeLance>(),
        _ => throw new ArgumentOutOfRangeException(nameof(form))
    };

    private static bool ValidType(int type) => type > 0 && type < ProjectileLoader.ProjectileCount;

    internal static bool Weapon(Item item) => !item.IsAir && item.damage > 0 && item.pick <= 0 &&
        item.axe <= 0 && item.hammer <= 0 && item.fishingPole <= 0 && item.mountType == MountID.None && item.tileWand < 0 &&
        !ItemID.Sets.DuplicationMenuToolsFilter[item.type] &&
        (item.buffType <= 0 || item.buffType >= Main.vanityPet.Length ||
            !Main.vanityPet[item.buffType] && !Main.lightPet[item.buffType]);

    private static bool WeaponProjectile(Item item, int type) =>
        ValidType(type) && !Main.projHook[type] && !ProjectileID.Sets.LightPet[type] &&
        // Vanilla also marks damaging minions (including the Stardust Dragon) as pets.
        (!Main.projPet[type] || ProjectileID.Sets.MinionSacrificable[type] || item.CountsAsClass(DamageClass.Summon));

    internal static bool Exchangeable(Item item, int type) => Weapon(item) && WeaponProjectile(item, type);

    internal static bool PureSwing(Item item) => Weapon(item) && !item.noMelee && item.shoot <= ProjectileID.None;

    internal static byte Classify(Item item)
    {
        if (!Weapon(item))
            return Needle;
        switch (item.type)
        {
            case ItemID.Zenith or ItemID.Meowmere or ItemID.Terrarian: return Disc;
            case ItemID.LastPrism or ItemID.LunarFlareBook: return Lance;
            case ItemID.StardustDragonStaff: return Seed;
            case ItemID.RainbowWhip: return Ribbon;
        }
        if (ValidType(item.shoot) && ProjectileID.Sets.IsAWhip[item.shoot])
            return Ribbon;
        if (item.type == ItemID.SDMG)
            return Needle;
        if (item.type == ItemID.Celeb2)
            return Weight;
        if (item.shoot > ProjectileID.None && !WeaponProjectile(item, item.shoot))
            return Needle;
        if (item.CountsAsClass(DamageClass.Summon))
            return Seed;
        if (item.CountsAsClass(DamageClass.Magic))
            return Ribbon;
        if (item.CountsAsClass(DamageClass.Ranged))
            return Needle;
        return item.CountsAsClass(DamageClass.Melee) ? Weight : Needle;
    }

    internal static (int Source, int Fallback) VisualSource(Player player)
    {
        Item held = player.HeldItem;
        if (held.IsAir)
            return (0, 0);
        int type = held.shoot;
        if (held.useAmmo != AmmoID.None)
        {
            // Ammo slots have priority over the main inventory. Never consume or invoke Shoot.
            for (int i = 0; i < 54; i++)
            {
                Item ammo = player.inventory[i < 4 ? 54 + i : i - 4];
                if (ammo.IsAir || ammo.ammo != held.useAmmo)
                    continue;
                if (ValidType(ammo.shoot))
                    type = ammo.shoot;
                break;
            }
        }
        return (ValidType(type) ? type : -held.type, held.type);
    }

    internal static Point VisualSize(int source, int fallbackSize)
    {
        int width, height;
        float scale;
        if (source > 0 && ContentSamples.ProjectilesByType?.TryGetValue(source, out Projectile projectile) == true && projectile != null)
            (width, height, scale) = (projectile.width, projectile.height, projectile.scale);
        else if (source < 0 && ContentSamples.ItemsByType?.TryGetValue(-source, out Item item) == true && item != null)
            (width, height, scale) = (item.width, item.height, item.scale);
        else
            return new Point(fallbackSize, fallbackSize);
        if (width <= 0 || height <= 0 || scale <= 0 || !float.IsFinite(scale))
            return new Point(fallbackSize, fallbackSize);

        int Pixels(int size) => (int)Math.Clamp(MathF.Round(size * scale), 14f, 92f);
        return new Point(Pixels(width), Pixels(height));
    }

    internal static Vector2 MirrorAim(SkyAiSession session, Vector2 origin, Vector2 target)
    {
        Rectangle arena = SkyAiLayout.Arena(session.Center);
        int wall = origin.X < session.At(0, 0).X ? arena.Left : arena.Right;
        return new Vector2(2 * wall * 16 - target.X, target.Y);
    }

    internal static Vector2 Launch(int form, Vector2 direction) =>
        direction * Stats(form).Speed - (form == Weight ? new Vector2(0, 4) : Vector2.Zero);

    private static Vector2 RibbonOffset(Vector2 initial, int t)
    {
        Vector2 normal = new Vector2(-initial.Y, initial.X).SafeNormalize(Vector2.UnitY);
        return initial * t + normal * (48 * MathF.Sin(MathHelper.TwoPi * t / 32));
    }

    private static Vector2 WeightStep(Vector2 initial, int t) =>
        new(initial.X, Math.Min(23f, initial.Y + 0.32f * t));

    // Age is the number of movements including the one about to be applied by Terraria.
    internal static Vector2 Advance(SkyAiProjectile shot, Vector2? seedTarget)
    {
        Projectile p = shot.Projectile;
        int t = shot.Age;
        Vector2 initial = shot.LockedVector;
        switch (shot.Variant)
        {
            case Disc:
                if (t > DiscTurn)
                {
                    Vector2 back = shot.Origin - p.Center;
                    p.velocity = back.LengthSquared() > 21 * 21 ? back.SafeNormalize(Vector2.Zero) * 21 : back;
                }
                p.rotation = t * 0.38f;
                return initial;
            case Weight:
                p.velocity = WeightStep(initial, t);
                break;
            case Ribbon:
                p.velocity = shot.Origin + RibbonOffset(initial, t) - p.Center;
                break;
            case Seed:
                if (t <= SeedLock)
                {
                    p.velocity *= 0.90f;
                    if (t == SeedLock)
                    {
                        // Peers wait at the stop until the owner's new vector arrives.
                        if (!seedTarget.HasValue)
                            return Vector2.Zero;
                        initial = (seedTarget.Value - (p.Center + p.velocity)).SafeNormalize(initial.SafeNormalize(Vector2.UnitX)) * 23;
                        p.netUpdate = true;
                    }
                }
                else
                    p.velocity = initial;
                break;
            case Lance:
                p.velocity = t <= LanceCharge ? Vector2.Zero : initial;
                break;
        }
        p.rotation = (p.velocity == Vector2.Zero ? initial : p.velocity).ToRotation();
        return initial;
    }

    internal static bool? Colliding(SkyAiProjectile shot, Rectangle target)
    {
        if (shot.Variant != Lance)
            return null;
        Vector2 tip = shot.Projectile.Center;
        Vector2 tail = tip - shot.LockedVector.SafeNormalize(Vector2.UnitX) * LanceLength;
        float distance = 0;
        return shot.Age > LanceCharge && Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(),
            tail, tip, Stats(Lance).Size, ref distance);
    }

    internal static void Line(SpriteBatch batch, Vector2 from, Vector2 to, float width, Color color)
    {
        Vector2 delta = to - from;
        batch.Draw(TextureAssets.MagicPixel.Value, from, new Rectangle(0, 0, 1, 1), color, delta.ToRotation(),
            new Vector2(0, 0.5f), new Vector2(delta.Length(), width), SpriteEffects.None, 0);
    }

    internal static void DrawWarning(SpriteBatch batch, int form, Vector2 start, Vector2 direction, float distance, Color color)
    {
        var stats = Stats(form);
        Vector2 initial = Launch(form, direction);
        Vector2 icon = start + direction * 88;
        void Segment(Vector2 a, Vector2 b)
        {
            Line(batch, a, b, stats.Size, color * 0.16f);
            Line(batch, a, b, 2, color * 0.88f);
        }

        if (form is Ribbon or Weight)
        {
            int steps = Math.Clamp((int)MathF.Ceiling(distance / stats.Speed), 24, stats.Lifetime);
            Vector2 previous = start;
            for (int t = 1; t <= steps; t++)
            {
                Vector2 next = form == Ribbon ? start + RibbonOffset(initial, t) : previous + WeightStep(initial, t);
                Segment(previous, next);
                if (t == 6)
                    icon = next;
                previous = next;
            }
        }
        else
        {
            // Show the disc's actual turning point and only the known, pre-lock part of a seed.
            if (form == Disc)
                icon = start + initial * DiscTurn;
            if (form == Seed)
                icon = start + initial * (9 * (1 - MathF.Pow(0.90f, SeedLock)));
            Segment(start, form is Disc or Seed ? icon : start + direction * Math.Max(LanceLength, distance));
        }
        Texture2D texture = TextureAssets.Projectile[ModContent.ProjectileType<ClaudeMirror>()].Value;
        Rectangle frame = texture.Frame(1, Count, 0, form);
        batch.Draw(texture, icon, frame, Color.White * 0.90f, direction.ToRotation(),
            frame.Size() / 2, 1f, SpriteEffects.None, 0);
    }

    internal static void Draw(ClaudeExchange shot)
    {
        if (Main.netMode == NetmodeID.Server || (uint)shot.Variant >= Count)
            return;
        Projectile p = shot.Projectile;
        SpriteBatch batch = Main.spriteBatch;
        Vector2 center = p.Center - Main.screenPosition;
        Color edge = new(255, 152, 78);
        Color core = new(255, 248, 216);
        Vector2 direction = shot.LockedVector.SafeNormalize(Vector2.UnitX);
        if (shot.Variant == Needle)
        {
            float length = Math.Min(shot.Age * 30, 104);
            Line(batch, center - direction * length, center, 9, edge * 0.63f);
            Line(batch, center - direction * (length * 0.78f), center, 4, core);
        }
        else if (shot.Variant == Lance)
        {
            bool charging = shot.Age <= LanceCharge;
            Vector2 tail = center - direction * LanceLength;
            Line(batch, tail, center, Stats(Lance).Size, edge * (charging ? 0.24f : 0.85f));
            Line(batch, tail, center, charging ? 2 : 6, core * (charging ? 0.55f : 1f));
            if (charging)
            {
                Vector2 ahead = center + direction * 280;
                Line(batch, center, ahead, Stats(Lance).Size, edge * 0.22f);
                Line(batch, center, ahead, 2, core * 0.75f);
            }
        }
        Texture2D texture = TextureAssets.Projectile[p.type].Value;
        Rectangle frame = texture.Frame(1, Main.projFrames[p.type], 0, p.frame);
        float scale = shot.Variant switch
        {
            Needle => 1.6f,
            Ribbon => 1.5f,
            Seed => 1.45f,
            _ => 1f
        };
        if (shot.Variant is Disc or Weight)
            Outline(batch, texture, center, frame, p.rotation, scale, core * .72f);
        batch.Draw(texture, center, frame, Color.White, p.rotation, frame.Size() / 2, scale, SpriteEffects.None, 0);
        if (shot.Variant == Needle)
            Line(batch, center - direction * 10, center + direction * 13, 3, core);
    }

    internal static void Outline(SpriteBatch batch, Texture2D texture, Vector2 center, Rectangle frame,
        float rotation, float scale, Color tint)
    {
        for (int i = 0; i < 4; i++)
            batch.Draw(texture, center + (i * MathHelper.PiOver2).ToRotationVector2() * 2, frame, tint,
                rotation, frame.Size() / 2, scale, SpriteEffects.None, 0);
    }
}

public abstract class ClaudeExchange : SkyAiProjectile
{
    public sealed override SkyAiKind Kind => SkyAiKind.Claude;
    protected abstract byte Form { get; }
    internal bool MatchesForm => Projectile.ai[2] == Form;

    public sealed override void SetStaticDefaults() => Main.projFrames[Type] = ClaudeArsenal.Stats(Form).Frames;

    public sealed override void SetDefaults()
    {
        var stats = ClaudeArsenal.Stats(Form);
        Projectile.width = Projectile.height = stats.Size;
        Projectile.timeLeft = stats.Lifetime;
        Projectile.aiStyle = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.penetrate = Form == ClaudeArsenal.Disc ? 2 : 1;
        Projectile.usesLocalNPCImmunity = Form == ClaudeArsenal.Disc;
        Projectile.localNPCHitCooldown = 18;
        Projectile.CritChance = 0;
        Projectile.ContinuouslyUpdateDamageStats = false;
    }

    protected sealed override void OnSpawned(IEntitySource source, SkyAiSession session)
    {
        if (source is not EntitySource_ItemUse_WithAmmo use)
        {
            Projectile.active = false;
            return;
        }
        Projectile.ai[2] = Form;
        // ApplyStatsFromSource has already injected the weapon's crit and armor penetration.
        Projectile.DamageType = use.Item.DamageType;
    }

    protected sealed override void WriteExtraProjectileAI(BinaryWriter writer)
    {
        writer.Write(Projectile.DamageType.Type);
        writer.Write(Projectile.CritChance);
        writer.Write(Projectile.ArmorPenetration);
    }

    protected sealed override void ReadExtraProjectileAI(BinaryReader reader)
    {
        int type = reader.ReadInt32(), crit = reader.ReadInt32(), penetration = reader.ReadInt32();
        if ((uint)type >= DamageClassLoader.DamageClassCount || crit < 0 || penetration < 0 || !MatchesForm)
        {
            Projectile.active = false;
            return;
        }
        Projectile.DamageType = DamageClassLoader.GetDamageClass(type);
        Projectile.CritChance = crit;
        Projectile.ArmorPenetration = penetration;
        Projectile.timeLeft = Math.Max(1, ClaudeArsenal.Stats(Form).Lifetime - Age);
    }

    public sealed override void AI()
    {
        var stats = ClaudeArsenal.Stats(Form);
        if (!MatchesForm || (uint)Age >= stats.Lifetime || Projectile.ai[1] != Age)
        {
            Projectile.Kill();
            return;
        }
        Age++;
        Vector2? target = Form == ClaudeArsenal.Seed && Age == ClaudeArsenal.SeedLock &&
            Projectile.owner == Main.myPlayer ? Session.Boss.NPC.Center : null;
        LockedVector = ClaudeArsenal.Advance(this, target);
        Projectile.frame = Form switch
        {
            ClaudeArsenal.Seed => Age >= ClaudeArsenal.SeedLock ? 1 : 0,
            ClaudeArsenal.Lance => Age > ClaudeArsenal.LanceCharge ? 1 : 0,
            _ => (Age - 1) / 5 % stats.Frames
        };
    }

    public override bool? CanDamage() => Form == ClaudeArsenal.Lance && Age <= ClaudeArsenal.LanceCharge ? false : null;

    public sealed override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        ClaudeArsenal.Colliding(this, targetHitbox);

    public sealed override bool PreDraw(ref Color lightColor)
    {
        ClaudeArsenal.Draw(this);
        return false;
    }
}
