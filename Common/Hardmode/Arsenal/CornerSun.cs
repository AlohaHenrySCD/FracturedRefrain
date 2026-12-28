using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class CornerSun : ArsenalWeapon
{
    public override void SetStaticDefaults() => Item.staff[Type] = true;
    public override void SetDefaults() => Equip<Sunbeam>(DamageClass.Magic, 224, 16, 21, 10);
    public override void AddRecipes() => CreateRecipe().AddIngredient<TrapRubbing>(3)
        .AddIngredient(ItemID.LihzahrdPowerCell).AddTile(TileID.MythrilAnvil).Register();
    public override bool AltFunctionUse(Player player) => true;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        int lens = ModContent.ProjectileType<CornerLens>();
        bool placing = player.altFunctionUse == 2;
        Projectile first = null, second = null;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != lens || (!placing && !p.WithinRange(pos, 1000))) continue;
            if (first == null || p.timeLeft < first.timeLeft)
            {
                second = first;
                first = p;
            }
            else second = p;
        }
        if (placing)
        {
            if (second != null) first.Kill();
            Vector2 dir = (Main.MouseWorld - pos).SafeNormalize(Vector2.UnitX);
            Projectile.NewProjectile(source, pos + dir * Math.Min(800, pos.Distance(Main.MouseWorld)),
                Vector2.Zero, lens, 0, 0, player.whoAmI);
            return;
        }

        // Snapshot the two fixed bends once per paid pulse. All branches draw from
        // one budget even when the cursor sweeps back across the incoming light.
        var cast = new ExplorationRules.BeamCast(damage, Main.maxNPCs);
        Vector2 focus = first == null ? Main.MouseWorld : Nearest(Main.MouseWorld, 300)?.Center ?? Main.MouseWorld;
        if (first == null)
        {
            Ray(pos, focus, 0, Sunbeam.Direct);
            return;
        }
        Ray(pos, first.Center, 0, Sunbeam.Feed);
        for (int i = 0; i < 3; i++)
        {
            if (second != null) Ray(first.Center, second.Center, 1, Sunbeam.Bridge + i);
            Ray((second ?? first).Center, focus, second == null ? 1 : 2, Sunbeam.Exit + i);
        }

        void Ray(Vector2 start, Vector2 end, int depth, int kind)
        {
            int slot = Projectile.NewProjectile(source, start, Vector2.Zero, Item.shoot,
                cast.RayDamage(depth), kb, player.whoAmI, end.X, end.Y, kind);
            if ((uint)slot < Main.maxProjectiles && Main.projectile[slot].ModProjectile is Sunbeam beam)
                beam.Cast = cast;
        }
    }
}

public sealed class CornerLens : ArsenalShot
{
    public override void SetDefaults()
    {
        Setup(DamageClass.Magic, 20, 720);
        Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override void SendExtraAI(System.IO.BinaryWriter writer) => writer.Write((short)Projectile.timeLeft);
    public override void ReceiveExtraAI(System.IO.BinaryReader reader) => Projectile.timeLeft = reader.ReadInt16();
    public override void AI()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        if (Main.netMode == NetmodeID.Server) return;
        if (Projectile.timeLeft == 720)
            SoundEngine.PlaySound(SoundID.Item25 with { Volume = .45f, Pitch = .28f }, Projectile.Center);
        Projectile.rotation += .025f;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        float flare = Math.Max(0, 1 - (720 - Projectile.timeLeft) / 14f);
        float life = Math.Min(1, Projectile.timeLeft / 35f);
        Glow(Projectile.Center, 58 + 46 * flare, Color.DarkOrange, life * (.38f + flare * .5f));
        Projectile.scale = 1.25f + .38f * flare;
        DrawCentered(Color.Lerp(lightColor, Color.White, .75f) * life);
        Star(Projectile.Center, 72, Color.LemonChiffon, flare, Projectile.rotation);
        return false;
    }
}

public sealed class Sunbeam : ArsenalShot
{
    // ai[0..1] = world focus or fixed lens, ai[2] = path and colour lane.
    internal const int Feed = -1, Direct = 0, Exit = 1, Bridge = 4;
    internal ExplorationRules.BeamCast Cast;
    private int Kind => (int)Projectile.ai[2];
    private int Lane => Kind <= Direct ? 0 : (Kind - Exit) % 3 - 1;
    private Vector2 Focus => new(Projectile.ai[0], Projectile.ai[1]);
    private Vector2 lastSent;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2100;
    public override void SetDefaults() => Setup(DamageClass.Magic, 8, 16);
    public override void SendExtraAI(System.IO.BinaryWriter writer) => writer.Write((byte)Projectile.timeLeft);
    public override void ReceiveExtraAI(System.IO.BinaryReader reader) => Projectile.timeLeft = reader.ReadByte();
    public override bool? CanDamage() => Mine && Cast != null ? null : false;
    public override bool? CanHitNPC(NPC target) => Cast?.CanHit(target.whoAmI) == true ? null : false;
    public override void AI()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        if (Kind <= Direct) Projectile.Center = Owner.MountedCenter;
        if (!Mine || Kind == Feed || Kind >= Bridge) return;
        Vector2 focus = Main.MouseWorld;
        if (Kind != Direct && ArsenalWeapon.Nearest(focus, 300) is NPC enemy) focus = enemy.Center;
        if (Projectile.timeLeft == 16) lastSent = Focus;
        Projectile.ai[0] = focus.X;
        Projectile.ai[1] = focus.Y;
        if (Projectile.timeLeft % 4 == 0 && Vector2.DistanceSquared(lastSent, focus) > 16)
        {
            lastSent = focus;
            Projectile.netUpdate = true;
        }
    }

    // Split the spectrum halfway to the focal point and rejoin it there.
    // Collision and light share exactly the same three segments.
    private void Path(out Vector2 split, out Vector2 focus, out Vector2 end)
    {
        Vector2 at = Projectile.Center;
        Vector2 axis = (Focus - at).SafeNormalize(Vector2.UnitX * Owner.direction);
        bool fixedEnd = Kind == Feed || Kind >= Bridge;
        float distance = fixedEnd ? at.Distance(Focus) : Math.Clamp(at.Distance(Focus), 1, 1500);
        focus = fixedEnd ? Focus : at + axis * distance;
        split = (at + focus) * .5f + new Vector2(-axis.Y, axis.X) * (Lane * Math.Min(27, distance * .08f));
        end = fixedEnd ? focus : at + axis * 1500;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        int raw = Projectile.damage;
        if (raw > 0) modifiers.SourceDamage *= (float)Cast.Take(target.whoAmI, raw) / raw;
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Path(out Vector2 split, out Vector2 focus, out Vector2 end);
        return Crosses(Projectile.Center, split) || Crosses(split, focus) || Crosses(focus, end);

        bool Crosses(Vector2 a, Vector2 b)
        {
            float point = 0;
            return a != b && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                a, b, 12, ref point);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Path(out Vector2 split, out Vector2 focus, out Vector2 end);
        float fade = Math.Min(1, Projectile.timeLeft / 4f);
        float pulse = Math.Max(0, (Projectile.timeLeft - 8) / 8f);
        Color hue = Lane < 0 ? new Color(255, 92, 49) : Lane > 0 ? new Color(54, 220, 245) : Color.Gold;
        if (Lane == 0)
        {
            Beam(Projectile.Center, end, 33, Color.DarkOrange, .27f * fade);
            Glow(focus, 56 + 48 * pulse, Color.Gold, .42f * fade);
            Star(focus, 48 + 58 * pulse, Color.LemonChiffon, (.48f + .4f * pulse) * fade,
                Projectile.timeLeft * .08f);
            Beam(focus, end, 14, Color.LemonChiffon, .82f * fade);
        }
        Beam(Projectile.Center, split, 14, hue, .78f * fade);
        Beam(split, focus, 14, hue, .78f * fade);
        float phase = 1 - Projectile.timeLeft / 16f;
        Vector2 a = phase < .5f ? Projectile.Center : split;
        Vector2 b = phase < .5f ? split : focus;
        Streak(a, Vector2.Lerp(a, b, phase * 2 % 1), 18, hue, .86f * fade);
        return false;
    }
}
