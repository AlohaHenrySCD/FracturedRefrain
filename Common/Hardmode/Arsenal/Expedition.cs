using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

internal static class ExpeditionDraw
{
    internal static void Line(Vector2 a, Vector2 b, float width, Color color)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Main.EntitySpriteDraw(TextureAssets.MagicPixel.Value, a - Main.screenPosition,
            new Rectangle(0, 0, 1, 1), color, (b - a).ToRotation(), new Vector2(0, .5f),
            new Vector2(a.Distance(b), width), SpriteEffects.None);
    }

    internal static void Ring(Vector2 at, float radius, Color color, float width = 2)
    {
        if (Main.netMode == NetmodeID.Server) return;
        Vector2 last = at + Vector2.UnitX * radius;
        for (int i = 1; i <= 32; i++)
        {
            Vector2 next = at + (i * MathHelper.TwoPi / 32).ToRotationVector2() * radius;
            Line(last, next, width, color);
            last = next;
        }
    }
}

public sealed class ThousandEyes : ArsenalWeapon
{
    private int round, eyes;
    private ulong last;
    public override void SetDefaults() => Equip<WatchingArrow>(DamageClass.Ranged, 186, 21, 19, ammo: AmmoID.Arrow);
    public override void AddRecipes() => CreateRecipe().AddIngredient<SunPrism>(4)
        .AddIngredient(ItemID.ChlorophyteBar, 8).AddTile(TileID.MythrilAnvil).Register();

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Span<int> locks = stackalloc int[5];
        int count = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.friendly || npc.CountsAsACritter || !npc.CanBeChasedBy() ||
                !npc.WithinRange(Main.MouseWorld, 380) || !npc.WithinRange(pos, 1000)) continue;
            int j = count;
            while (j > 0 && npc.DistanceSQ(Main.MouseWorld) < Main.npc[locks[j - 1]].DistanceSQ(Main.MouseWorld))
            {
                if (j < 5) locks[j] = locks[j - 1];
                j--;
            }
            if (j < 5) locks[j] = npc.whoAmI;
            count = Math.Min(5, count + 1);
        }
        ulong gap = Main.GameUpdateCount - last;
        last = Main.GameUpdateCount;
        round = ExplorationRules.Beat(round, gap);
        eyes = gap > 42 ? 1 : Math.Min(3, eyes + 1);
        Vector2 dir = v.SafeNormalize(Vector2.UnitX);
        int arrowDamage = (int)(damage * .48f);
        Projectile.NewProjectile(source, pos, Vector2.Zero, ModContent.ProjectileType<ExpeditionArray>(),
            arrowDamage, kb, player.whoAmI, dir.ToRotation(), 0, eyes);
        // Each eye borrows one of the five shots. The centre arrow always leaves the bow.
        for (int i = 0; i < 5 - eyes; i++)
        {
            int index = ExplorationRules.EyeTarget(i, count, round);
            int id = index < 0 ? -1 : locks[index];
            Vector2 aim = id < 0 ? dir : (Main.npc[id].Center - pos).SafeNormalize(dir);
            int lane = i switch { 0 => 0, 1 => -1, 2 => 1, _ => -2 };
            Projectile.NewProjectile(source, pos, aim.RotatedBy(lane * (id < 0 ? .035f : .17f)) * 13,
                Item.shoot, arrowDamage, kb, player.whoAmI, id + 1, ExplorationRules.RingCarrier(lane + 2, round) ? 1 : 0);
        }
    }
}

public sealed class WatchingArrow : ArsenalShot
{
    public override void SetDefaults()
    {
        Setup(DamageClass.Ranged, 18, 100, tiles: true);
        Projectile.extraUpdates = 1;
        Projectile.penetrate = 1;
    }
    public override void AI()
    {
        if (Projectile.ai[2] == 1) Projectile.extraUpdates = 2;
        if (Target((int)Projectile.ai[0] - 1) is NPC target)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 16, .16f);
        Face(DustID.GoldFlame);
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Projectile.ai[1] <= 0 || target.friendly || target.CountsAsACritter) return;
        Projectile.ai[1] = 0;
        Spawn<ExpeditionArray>(Projectile.Center, Vector2.Zero, 2, 0, -1);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        // The carrier is independent of the number of arrows sharing a lock.
        bool carrier = Projectile.ai[1] == 1;
        DrawCentered(carrier ? Color.White : Color.Lerp(lightColor, new Color(85, 192, 220), .55f));
        WatchingPlumage.Flight(Projectile, carrier);
        return false;
    }
}

public sealed class DungeonRequiem : ArsenalWeapon
{
    public override void SetDefaults()
    {
        Equip<OrganPipe>(DamageClass.Magic, 180, 22, mana: 14);
        Item.UseSound = SoundID.Item26;
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Ectoplasm, 10)
        .AddIngredient(ItemID.Bone, 30).AddTile(TileID.MythrilAnvil).Register();

    private static Projectile Chorus(Player player)
    {
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.ModProjectile is ExpeditionArray && p.ai[1] is >= 1 and <= 3)
                return p;
        return null;
    }

    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player) => player.altFunctionUse != 2 || Chorus(player)?.ai[1] == 3;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Projectile prior = Chorus(player);
        bool finale = player.altFunctionUse == 2;
        if (finale && prior?.ai[1] != 3) return;
        int beat = finale ? 4 : prior == null ? 1 : (int)prior.ai[1] % 3 + 1;
        prior?.Kill();
        Vector2 dir = v.SafeNormalize(Vector2.UnitX);
        int target = (Nearest(Main.MouseWorld, 450)?.whoAmI ?? -1) + 1;
        Projectile.NewProjectile(source, pos, Vector2.Zero, ModContent.ProjectileType<ExpeditionArray>(),
            finale ? (int)(damage * .45f) : 0, kb, player.whoAmI, dir.ToRotation(), beat, target);
        if (finale) return;
        if (beat == 3)
        {
            Projectile.NewProjectile(source, pos - dir * 56, dir * 20, Item.shoot,
                (int)(damage * 4.5f), kb, player.whoAmI, 0, 3);
            return;
        }
        for (int i = -1; i <= 1; i++)
        {
            bool lance = beat == 2 && i != 0;
            Vector2 axis = dir.RotatedBy(i * (lance ? .84f : .32f));
            Vector2 velocity = dir.RotatedBy(i * (lance ? .32f : -.12f)) * (lance ? 17 : 13);
            Projectile.NewProjectile(source, pos - axis * 75, velocity, Item.shoot,
                (int)(damage * .84f), kb, player.whoAmI, target, lance ? 2 : 1);
        }
    }
}

public sealed class OrganPipe : ArsenalShot
{
    public override void SetDefaults()
    {
        Setup(DamageClass.Magic, 18, 108);
        Projectile.extraUpdates = 1;
    }
    public override void AI()
    {
        if (Projectile.ai[1] == 3)
        {
            if (Projectile.width != 80) Projectile.Resize(80, 80);
        }
        else if (Target((int)Projectile.ai[0] - 1) is NPC target)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 15, .12f);
        Face(DustID.DungeonSpirit);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        RequiemDraw.SoulFire(Projectile);
        if (Projectile.ai[1] == 2) DrawCentered(Color.White);
        return false;
    }
}

public sealed class ExpeditionArray : ArsenalShot
{
    // ai[0] = bearing, ai[1] = -1 bloom, 0 bow, 1..3 organ, 4 finale.
    // ai[2] = eye count for the bow, target slot + 1 for the organ.
    public override string Texture => "Terraria/Images/Projectile_1";
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 220;
    public override void SetDefaults() => Setup(DamageClass.Ranged, 8, 43);
    private int Lifetime => Projectile.ai[1] is >= 1 and <= 3 ? 43 : 22;
    private float Radius => (23 - Projectile.timeLeft) * 8;
    public override bool? CanDamage() => Projectile.ai[1] < 0 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        targetHitbox.Distance(Projectile.Center) <= Radius;
    public override void AI()
    {
        int beat = (int)Projectile.ai[1];
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, Lifetime);
        if (beat < 0) return;
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        Projectile.Center = Owner.MountedCenter;
        int age = Lifetime - Projectile.timeLeft;
        if (beat == 0)
        {
            if (age is 4 or 8 or 12 && age / 4 <= Projectile.ai[2]) Snipe(age / 4 - 1);
            return;
        }
        if (age == 0)
        {
            Projectile.DamageType = DamageClass.Magic;
            if (Main.netMode != NetmodeID.Server && beat >= 3)
                SoundEngine.PlaySound(SoundID.Item29 with { Pitch = beat == 3 ? -.35f : -.55f }, Projectile.Center);
        }
        if (beat == 4 && age is 0 or 4 or 8) Chord(age / 4);
    }

    internal static Vector2 EyeOrigin(Vector2 at, float bearing, int eye)
    {
        float angle = bearing + (eye == 0 ? 0 : eye == 1 ? .72f : -.72f);
        Vector2 point = at - angle.ToRotationVector2() * (eye == 0 ? 72 : 62);
        // A wall behind the archer must neither swallow the volley nor let an eye shoot through it.
        return Collision.CanHitLine(at, 1, 1, point, 1, 1) &&
            !Collision.SolidCollision(point - new Vector2(9), 18, 18) ? point : at;
    }

    private void Snipe(int eye)
    {
        Vector2 at = EyeOrigin(Projectile.Center, Projectile.ai[0], eye);
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item91 with { Volume = .32f, Pitch = .15f }, at);
        if (!Mine) return;
        NPC target = null;
        float range = 900;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.CanBeChasedBy() || npc.friendly || npc.CountsAsACritter || !npc.WithinRange(at, range) ||
                !Collision.CanHitLine(at, 1, 1, npc.position, npc.width, npc.height)) continue;
            range = npc.Distance(at);
            target = npc;
        }
        Vector2 dir = Projectile.ai[0].ToRotationVector2();
        if (target != null) dir = (target.Center - at).SafeNormalize(dir);
        Spawn<WatchingArrow>(at, dir * 16, 1, (target?.whoAmI ?? -1) + 1, 0, 1);
    }

    private void Chord(int group)
    {
        if (!Mine) return;
        Vector2 aim = Projectile.ai[0].ToRotationVector2();
        for (int i = group * 4; i < group * 4 + 4; i++)
        {
            float rank = (i / 2 + .5f) * (i % 2 == 0 ? 1 : -1);
            Vector2 at = Projectile.Center - aim.RotatedBy(rank * .24f) * (99 - Math.Abs(rank) * 5);
            Spawn<OrganPipe>(at, aim.RotatedBy(rank * .09f) * 15, 1, Projectile.ai[2], i % 2 + 1);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Projectile.timeLeft > Lifetime) return false;
        int beat = (int)Projectile.ai[1];
        Vector2 at = Projectile.Center;
        // Draw the bloom on the spawned piercing wave itself, never on arrow death or a hit flash.
        if (Projectile.ai[1] == -1) WatchingPlumage.Bloom(at, Radius, Projectile.timeLeft);
        else if (beat == 0) WatchingPlumage.Release(at, Projectile.ai[0], Projectile.timeLeft, (int)Projectile.ai[2]);
        else if (beat > 0) RequiemDraw.Pipes(at, Projectile.ai[0], beat, Projectile.timeLeft, Lifetime - Projectile.timeLeft);
        return false;
    }
}
