using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.WeaponLight;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class UniversalRoar : ArsenalWeapon
{
    public override void SetDefaults() => Equip<GearBlade>(DamageClass.Melee, 180, 30, rarity: ItemRarityID.Lime);
    public override void AddRecipes()
    {
        Works().AddIngredient<TideChapter>().Register();
        Works().AddIngredient<DriveShaft>().Register();
    }

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 focus = pos + v.SafeNormalize(Vector2.UnitX) * Math.Clamp(pos.Distance(Main.MouseWorld), 100, 560);
        for (int i = 0; i < 5; i++)
            Projectile.NewProjectile(source, pos, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI, i, focus.X, focus.Y);
    }
}

public sealed class GearBlade : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 30, 56);
    // Five independent cuts. Only the central blade survives as the assembled sword.
    private const int Return = -1, Drive = -2;
    private bool Assembled => Projectile.ai[0] < 0;
    public override void AI()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        int t = 56 - Projectile.timeLeft;
        Vector2 hub = new(Projectile.ai[1], Projectile.ai[2]);
        if (!Assembled && t < 16)
        {
            int lane = (int)Projectile.ai[0];
            Vector2 spoke = (lane * MathHelper.TwoPi / 5 + .4f).ToRotationVector2();
            // Spread, cross through the cursor in staggered pairs, then fold in.
            int arrive = 6 + lane % 3;
            Vector2 goal;
            if (t < arrive)
                goal = Vector2.Lerp(Projectile.Center, hub + spoke * 95, 1f / (arrive - t));
            else
            {
                float radius = t < 13 ? Math.Max(-72, 95 - (t - arrive + 1) * 38) : -24 * (15 - t);
                goal = hub + spoke * radius;
            }
            Projectile.velocity = goal - Projectile.Center;
            Projectile.rotation = Projectile.velocity.ToRotation();
            return;
        }
        if (!Assembled)
        {
            if (Projectile.ai[0] != 0) { Projectile.Kill(); return; }
            if (!Mine) { Projectile.velocity = Vector2.Zero; return; }
            bool drive = Owner.HeldItem.ModItem is UniversalRoar && Main.mouseRight && !Owner.mouseInterface;
            Projectile.ai[0] = drive ? Drive : Return;
            Projectile.velocity = (drive ? Main.MouseWorld - hub : Owner.Center - hub)
                .SafeNormalize(Vector2.UnitX * Owner.direction) * 34;
            Projectile.netUpdate = true;
        }
        if (Projectile.width == 30)
        {
            Array.Clear(Projectile.localNPCImmunity);
            Projectile.Resize(72, 72);
            Projectile.scale = 2;
            Projectile.ArmorPenetration += 40;
            Projectile.timeLeft = Projectile.ai[0] == Drive ? 16 : 40;
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item71 with { Volume = .58f }, hub);
        }
        if (Projectile.ai[0] == Return)
        {
            if (Owner.WithinRange(Projectile.Center, 35)) { Projectile.Kill(); return; }
            Projectile.velocity = (Owner.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 34;
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (projHitbox.Intersects(targetHitbox)) return true;
        float dist = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - Projectile.velocity, Projectile.Center, Assembled ? 44 : 14, ref dist);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 at = Projectile.Center;
        if (!Assembled)
        {
            Streak(at - Projectile.velocity, at, 12, Color.LightSkyBlue, .36f);
            return DrawCentered(Color.White);
        }
        Vector2 axis = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 normal = new(-axis.Y, axis.X);
        float spread = Math.Max(0, 1 - at.Distance(new Vector2(Projectile.ai[1], Projectile.ai[2])) / 150);
        Color tint = Projectile.ai[0] == Drive ? Color.Orange : Color.DeepSkyBlue;
        Glow(at, 116, tint, .25f + .2f * spread);
        var blade = TextureAssets.Projectile[Type].Value;
        for (int i = -2; i <= 2; i++)
        {
            int slot = Math.Abs(i);
            Vector2 joint = at + normal * i * (7 + spread * 4) - axis * (slot * 11);
            Streak(joint - axis * (96 - slot * 17), joint, 11, tint, .45f);
            if (i != 0)
                Main.EntitySpriteDraw(blade, joint - Main.screenPosition, null, Color.White,
                    Projectile.rotation - i * (.16f + spread * .26f), blade.Size() / 2, 1.3f, Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
        }
        DrawCentered(Color.White);
        Star(at + axis * 26, 32 + spread * 48, tint, .7f, Projectile.rotation);
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers) =>
        modifiers.SourceDamage *= Projectile.ai[0] == Drive ? 2.45f : Assembled ? 2.2f : .55f;
}

public sealed class SiegeBreaker : ArsenalWeapon
{
    public override void SetDefaults() => Equip<JetHammer>(DamageClass.Melee, 268, 17, 25, rarity: ItemRarityID.Lime);
    public override void AddRecipes() => Works().Register();
    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[Item.shoot] > 0 &&
            (Find(player.whoAmI, Item.shoot, 1) != null || Find(player.whoAmI, Item.shoot, 2) != null))
            return false;
        return player.altFunctionUse != 2 || player.GetModPlayer<MachinePlayer>().Ready;
    }

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        bool rush = player.altFunctionUse == 2;
        MachinePlayer machine = player.GetModPlayer<MachinePlayer>();
        bool follow = rush && machine.Pursuit > 0;
        if (rush && !machine.Launch(follow)) return;
        Projectile.NewProjectile(source, pos, v.SafeNormalize(Vector2.UnitX) * 25, Item.shoot,
            damage, kb, player.whoAmI, rush ? 1 : 0, 0, rush ? (follow ? 1 : 0) : ReturnFlight.Focus(pos));
    }
}

public sealed class MachinePlayer : ModPlayer
{
    internal int Cooldown, Overclock, Pursuit;
    internal bool OnFoot => !Player.mount.Active && !Player.CCed && !Player.pulley &&
        Player.grappling[0] < 0 && !Player.tongued && !Player.isOperatingAnotherEntity;
    internal bool Ready => (Cooldown == 0 || Pursuit > 0) && OnFoot;
    private int shield;

    internal bool Launch(bool follow)
    {
        if (!Ready) return false;
        if (!follow) Cooldown = MachineRules.RushCooldown;
        Pursuit = 0;
        shield = follow ? 6 : 15;
        return true;
    }

    public override void PostUpdateEquips()
    {
        if (Cooldown > 0) Cooldown--;
        if (Overclock > 0) Overclock--;
        if (Pursuit > 0) Pursuit--;
        if (shield <= 0) return;
        shield--;
        Player.noKnockback = true;
        Player.endurance += .65f;
    }

    public override void UpdateDead() => Pursuit = shield = Overclock = 0;
}

public sealed class JetHammer : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 84, 56);
    public override bool ShouldUpdatePosition() => Projectile.ai[0] == 0;
    private bool Diving => Projectile.ai[0] == 2;
    private bool Returning => Projectile.ai[1] > ReturnFlight.OutwardTicks;

    public override bool? CanHitNPC(NPC target) =>
        Projectile.ai[0] == 0 && ReturnFlight.RepeatedSegment(Projectile, target) ? false : null;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Projectile.ai[0] == 0 && Returning)
            modifiers.SourceDamage *= .55f;
    }

    private void Throw()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        int age = (int)Projectile.ai[1]++;
        if (age == ReturnFlight.OutwardTicks)
        {
            Array.Clear(Projectile.localNPCImmunity);
            if (Mine) Projectile.netUpdate = true;
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -.26f, Volume = .36f }, Projectile.Center);
        }
        if (!Returning)
            ReturnFlight.Guide(Projectile, Projectile.ai[2], .12f);
        else if (!ReturnFlight.Recall(Projectile, Owner, 32)) return;

        // Keep the head pointed forward under thrust. The brake releases the shaft
        // into a spin when the blue reverse jets take over.
        Projectile.rotation = Projectile.velocity.ToRotation() - MathHelper.PiOver4;
        if (Returning) Projectile.rotation += (age - ReturnFlight.OutwardTicks) * .49f;
    }

    public override void AI()
    {
        if (Projectile.ai[0] == 0)
        {
            Throw();
            return;
        }
        // Kill() alone does not stop the current NPC damage loop. A rush
        // consumes its only impact even if multiple hitboxes overlap.
        Projectile.penetrate = 1;
        if (!Owner.active || Owner.dead || Mine && (!Owner.GetModPlayer<MachinePlayer>().OnFoot ||
            Owner.HeldItem.ModItem is not SiegeBreaker))
        {
            Projectile.Kill();
            return;
        }
        int age = (int)Projectile.ai[1]++;
        Projectile.timeLeft = 42 - age;
        if (Mine)
        {
            bool held = Main.mouseRight && !Owner.mouseInterface && Main.hasFocus;
            if (!Diving && age >= 6 && !held)
            {
                Owner.velocity *= .25f;
                EndRush();
                return;
            }
            if (!Diving && age >= 15)
            {
                Projectile.ai[0] = 2;
                Projectile.velocity = new Vector2(Projectile.velocity.X * .22f, 29 * Owner.gravDir);
                Projectile.netUpdate = true;
            }
            if (!Diving)
            {
                float heading = Projectile.velocity.ToRotation();
                Vector2 aim = (Main.MouseWorld - Owner.Center).SafeNormalize(heading.ToRotationVector2());
                float turn = Math.Clamp(MathHelper.WrapAngle(aim.ToRotation() - heading), -.29f, .29f);
                Projectile.velocity = (heading + turn).ToRotationVector2() * (19 + age * .5f);
                if (age % 4 == 0) Projectile.netUpdate = true;
            }
            else if (age > 15 && (age >= 34 || Grounded()))
            {
                if (age < 34) Spawn<HammerBlast>(Owner.Center + Vector2.UnitY * Owner.height * .5f * Owner.gravDir,
                    Vector2.Zero, 2.8f, 1);
                Owner.velocity *= .25f;
                EndRush();
                return;
            }
            Owner.velocity = Projectile.velocity;
            Owner.fallStart = (int)(Owner.position.Y / 16);
            if (age is 0 or 15) SyncMovement();
        }
        Projectile.Center = Owner.Center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 40;
        Projectile.rotation = Projectile.velocity.ToRotation() - MathHelper.PiOver4;
        if (Main.netMode != NetmodeID.Server && age is 0 or 15)
            SoundEngine.PlaySound((Diving ? SoundID.Item62 : SoundID.Item74) with { Volume = .55f }, Owner.Center);
    }

    private bool Grounded()
    {
        Vector2 down = Vector2.UnitY * Owner.gravDir * 2;
        return Collision.TileCollision(Owner.position, down, Owner.width, Owner.height,
            fallThrough: Owner.controlDown, gravDir: (int)Owner.gravDir) != down;
    }

    private void SyncMovement()
    {
        if (Mine && Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: Projectile.owner);
    }

    private void EndRush()
    {
        SyncMovement();
        Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 at = Projectile.Center;
        Vector2 axis = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 normal = new(-axis.Y, axis.X);
        bool rushing = Projectile.ai[0] != 0;
        if (!rushing && Returning)
        {
            DrawReturn(at, axis);
            return DrawCentered(Color.White);
        }
        float heat = rushing ? Math.Min(1, Projectile.ai[1] / 15) : .28f;
        Vector2 vent = at + normal * 15 - axis * 15;
        float pulse = MathF.Sin(Projectile.timeLeft * 2.35f);
        Streak(vent - axis * (42 + heat * 66 + pulse * 8), vent, 22 + heat * 13, Color.OrangeRed, .68f);
        Streak(vent - axis * (32 + heat * 36), vent, 11 + heat * 6, Color.Gold, .85f);
        if (rushing)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 edge = at + normal * side * (35 - 10 * heat);
                Streak(edge - axis * 84, edge, 12, Color.DeepSkyBlue, .4f);
            }
            Star(vent, heat * 65, Color.Gold, .66f);
        }
        else AttackCues.Current(at - Projectile.velocity * 3, at, Projectile.timeLeft);
        return DrawCentered(Color.White);
    }

    private void DrawReturn(Vector2 at, Vector2 axis)
    {
        int ticks = (int)Projectile.ai[1] - ReturnFlight.OutwardTicks;
        float flare = Math.Clamp((9 - ticks) / 8f, 0, 1);
        Vector2 rotor = (Projectile.rotation + MathHelper.PiOver4).ToRotationVector2();
        // Short rotor vanes stay on the hammer. Don't draw a beam back to the owner.
        Glow(at, 96, WeaponTrace.Arc, .24f);
        Streak(at - axis * 96, at, 26, WeaponTrace.Arc, .58f);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 hub = at + rotor * (30 * side);
            Vector2 previous = hub;
            for (int k = 1; k <= 4; k++)
            {
                Vector2 next = at - axis * (k * 8) + rotor.RotatedBy(-k * .29f) * (30 * side);
                Streak(next, previous, 15 - k * 2, side < 0 ? WeaponTrace.Arc : WeaponTrace.Brass, .75f - k * .11f);
                previous = next;
            }
            Star(hub, 22 + 26 * flare, side < 0 ? WeaponTrace.Frost : WeaponTrace.Brass, .6f, Projectile.rotation);
        }
        if (flare > 0)
            Ring(at, 118 - flare * 62, WeaponTrace.Frost, .58f * flare, .43f, axis.ToRotation() + MathHelper.PiOver2);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[0] == 0)
        {
            ReturnFlight.Mark(Projectile, target);
            return;
        }
        if (!Mine || !Projectile.active) return;
        if (Owner.immuneTime < 10)
        {
            Owner.immune = true;
            Owner.SetImmuneTimeForAllTypes(10);
        }
        Owner.velocity = new Vector2(-Projectile.velocity.X * .46f, -10 * Owner.gravDir);
        if (Projectile.ai[2] == 0) Owner.GetModPlayer<MachinePlayer>().Pursuit = 36;
        Spawn<HammerBlast>(Projectile.Center, Vector2.Zero, Diving ? 2.8f : 2.4f, 1);
        EndRush();
    }
}

public sealed class CavalryRush : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 76, 18);
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        int t = 18 - Projectile.timeLeft;
        if (!Owner.active || Owner.dead || Owner.CCed || Owner.mount.Active ||
            Owner.HeldItem.type != ModContent.ItemType<SiegeBreaker>())
        {
            if (Mine) Projectile.Kill();
            return;
        }

        Projectile.Center = Owner.Center + Projectile.velocity * 2;
        Projectile.rotation = t * .45f;
        if (Mine)
        {
            if (t < 9 && Projectile.ai[1] == 0)
                Owner.velocity = Projectile.velocity;
            else if (t == 9 && Projectile.ai[1] == 0)
                Owner.velocity *= .3f;
        }
        if (Main.netMode != NetmodeID.Server)
            Dust.NewDust(Projectile.position, 76, 76, DustID.Torch);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Projectile.ai[1] != 0) return;
        Projectile.ai[1] = 1;
        Projectile.netUpdate = true;
        Owner.velocity = -Projectile.velocity * .5f;
        Spawn<HammerBlast>(Projectile.Center, Vector2.Zero);
    }
}

public sealed class HammerBlast : ArsenalShot
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        float fade = Projectile.timeLeft / 6f;
        Ring(Projectile.Center, Projectile.width * 1.24f, Color.Orange, .47f * fade);
        Projectile.scale = 1 + (1 - fade) * 1.6f;
        return DrawCentered(Color.White * (.62f * fade));
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Projectile.WithinRange(Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight()),
            Projectile.width * .5f);

    public override void SetDefaults() => Setup(DamageClass.Melee, 174, 6);
    public override bool? CanHitNPC(NPC target) =>
        Projectile.ai[0] == 1 && (uint)target.realLife < Main.maxNPCs &&
        Projectile.localNPCImmunity[target.realLife] != 0 ? false : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.ai[0] == 1 && (uint)target.realLife < Main.maxNPCs)
            Projectile.localNPCImmunity[target.realLife] = -1;
    }

    public override void AI()
    {
        if (Projectile.ai[0] == 1 && Projectile.width == 174)
        {
            Projectile.Resize(320, 320);
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item14 with { Volume = .56f }, Projectile.Center);
        }
        if (Main.netMode != NetmodeID.Server)
            for (int i = 0; i < 5; i++)
                Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.Torch);
    }
}

public sealed class ReverseEngineering : ArsenalWeapon
{
    public override void SetDefaults()
    {
        Equip<Rivet>(DamageClass.Ranged, 116, MachineRules.RivetInterval, 23, ammo: AmmoID.Bullet, rarity: ItemRarityID.Lime);
        Item.useLimitPerAnimation = 1;
    }
    public override void AddRecipes() => Works().Register();
    public override bool AltFunctionUse(Player player) => true;
    private static Projectile Assembly(Player player)
    {
        int type = ModContent.ProjectileType<GunAssembly>();
        return player.ownedProjectileCounts[type] > 0 ? Find(player.whoAmI, type) : null;
    }

    internal static int Mode(Player player) => (int)(Assembly(player)?.ai[0] ?? 0);

    public override float UseSpeedMultiplier(Player player)
    {
        if (player.altFunctionUse == 2) return 1;
        float speed = Mode(player) switch { 1 => 9f / 22, 2 => 9f / 12, _ => 1 };
        return player.GetModPlayer<MachinePlayer>().Overclock > 0 ? speed * MachineRules.OverclockSpeed : speed;
    }

    public override bool? CanAutoReuseItem(Player player) => player.altFunctionUse == 2 ? false : null;
    public override bool NeedsAmmo(Player player) => player.altFunctionUse != 2;
    public override bool CanConsumeAmmo(Item ammo, Player player) => player.altFunctionUse != 2;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Projectile assembly = Assembly(player);
        int mode = (int)(assembly?.ai[0] ?? 0);
        Vector2 axis = v.SafeNormalize(Vector2.UnitX * player.direction);
        if (player.altFunctionUse == 2)
        {
            Reclaim(player);
            assembly?.Kill();
            int next = (mode + 1) % 3;
            if (next != 0)
                Projectile.NewProjectile(source, player.MountedCenter, axis, ModContent.ProjectileType<GunAssembly>(),
                    0, 0, player.whoAmI, next);
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item37 with { Pitch = next * .16f - .2f }, player.Center);
            return;
        }
        if (mode == 0)
        {
            Projectile.NewProjectile(source, pos, v, Item.shoot, damage, kb, player.whoAmI, -1);
            return;
        }

        assembly.velocity = axis;
        assembly.ai[2] = 6;
        assembly.netUpdate = true;
        int slug = ModContent.ProjectileType<RailSlug>();
        if (mode == 1)
        {
            Projectile.NewProjectile(source, pos, axis * Math.Clamp(v.Length(), 20, 32), slug,
                (int)(damage * 2.6f), kb, player.whoAmI, 1);
            return;
        }

        // Both barrels resolve one ordinary ammo use. A blocked barrel retracts to the player.
        Vector2 focus = pos + axis * Math.Clamp(pos.Distance(Main.MouseWorld), 48, 920);
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 barrel = GunAssembly.Barrel(player, axis, side, assembly.ai[1]);
            Vector2 direction = (focus - barrel).SafeNormalize(axis);
            Projectile.NewProjectile(source, barrel, direction * Math.Clamp(v.Length(), 17, 28), slug,
                (int)(damage * .7f), kb, player.whoAmI, 2);
        }
    }

    private static void Reclaim(Player player)
    {
        int count = 0;
        var groups = new System.Collections.Generic.Dictionary<int, (Rivet first, int hits)>();
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.ModProjectile is not Rivet r) continue;
            if (r.Attached(out int root))
            {
                groups.TryGetValue(root, out var group);
                groups[root] = (group.first ?? r, group.hits + 1);
                count++;
            }
        }
        foreach (var group in groups.Values)
            group.first.Burst(group.hits);
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == player.whoAmI && p.ModProjectile is Rivet r) r.Recall();
        int duration = MachineRules.Overclock(count);
        if (duration == 0) return;
        player.GetModPlayer<MachinePlayer>().Overclock = duration;
    }
}

public sealed class Rivet : ArsenalShot
{
    // ai[0] is flight (-1), recall (-2), or the attached slot.
    // ai[1] counts attached ticks, ai[2] identifies the shared health pool.
    private AnchorLife segmentLife, rootLife;
    private int segmentType, rootType, bursting;
    private static int Root(NPC n) => n.realLife >= 0 ? n.realLife : n.whoAmI;

    public override void SetDefaults()
    {
        Setup(DamageClass.Ranged, 15, 100, tiles: true);
        Projectile.ArmorPenetration = 18;
    }

    public override bool? CanDamage() => Projectile.ai[0] >= 0 && bursting == 0 ? false : null;
    public override bool? CanHitNPC(NPC target)
    {
        if (bursting > 0) return target.whoAmI == (int)Projectile.ai[0] ? null : false;
        if (Projectile.ai[0] >= 0) return false;
        if (Projectile.ai[0] == -2 && Root(target) == (int)Projectile.ai[2]) return false;
        return null;
    }

    internal bool Attached(out int root)
    {
        root = (int)Projectile.ai[2];
        if (!Mine || Target((int)Projectile.ai[0]) is not NPC n || Root(n) != root || (uint)root >= Main.maxNPCs)
            return false;
        NPC body = Main.npc[root];
        return body.active && body.life > 0 && n.life > 0 && n.type == segmentType && body.type == rootType &&
            n.GetGlobalNPC<AnchorLife>() == segmentLife && body.GetGlobalNPC<AnchorLife>() == rootLife;
    }

    internal void Burst(int count)
    {
        if (!Attached(out _)) return;
        // Resolve before releasing the host, without a delayed slot-only projectile.
        Projectile.Center = Main.npc[(int)Projectile.ai[0]].Center;
        Array.Clear(Projectile.localNPCImmunity);
        bursting = count;
        Projectile.Damage();
        bursting = 0;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (bursting == 0) return;
        modifiers.SourceDamage *= MachineRules.Burst(bursting);
        modifiers.ArmorPenetration += 27;
    }

    internal void Recall()
    {
        if (!Mine || Projectile.ai[0] < -1) return;
        if (Projectile.ai[0] == -1) Projectile.ai[2] = -1;
        Projectile.ai[0] = -2;
        Projectile.timeLeft = 90;
        Projectile.tileCollide = false;
        Array.Clear(Projectile.localNPCImmunity);
        Projectile.netUpdate = true;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Projectile.ai[0] != -1) return;
        int root = Root(target);
        if ((uint)root >= Main.maxNPCs) { Projectile.Kill(); return; }
        int count = 0;
        Rivet oldest = null;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.ModProjectile is not Rivet r || p.ai[0] < 0) continue;
            if (oldest == null || p.ai[1] > oldest.Projectile.ai[1]) oldest = r;
            count++;
        }
        if (MachineRules.EvictRivet(count)) oldest.Recall();
        NPC body = Main.npc[root];
        segmentLife = target.GetGlobalNPC<AnchorLife>();
        rootLife = body.GetGlobalNPC<AnchorLife>();
        segmentType = target.type;
        rootType = body.type;
        Projectile.ai[0] = target.whoAmI;
        Projectile.ai[2] = root;
        Projectile.velocity = Vector2.Zero;
        Projectile.Center = target.Center;
        Projectile.tileCollide = false;
        Projectile.timeLeft = MachineRules.Residence + 90;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        if (Projectile.ai[0] == -1 && Projectile.timeLeft <= 50) Recall();
        if (Projectile.ai[0] >= 0)
        {
            Projectile.tileCollide = false;
            Projectile.timeLeft = MachineRules.Residence + 90 - (int)Projectile.ai[1];
            Projectile.ai[1]++;
            if (Mine && (!Attached(out _) || Projectile.ai[1] >= MachineRules.Residence)) Recall();
            else if (Target((int)Projectile.ai[0]) is NPC n) Projectile.Center = n.Center;
        }
        if (Projectile.ai[0] == -2)
        {
            if (Projectile.timeLeft > 90) Projectile.timeLeft = 90;
            Projectile.tileCollide = false;
            if (Owner.WithinRange(Projectile.Center, 32)) Projectile.Kill();
            else Projectile.velocity = (Owner.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 31;
        }
        Face(Projectile.ai[0] == -2 ? DustID.Electric : DustID.Torch);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Projectile.ai[0] == -2)
            AttackCues.Current(Projectile.Center - Projectile.velocity * 2, Projectile.Center, Projectile.timeLeft);
        return DrawCentered(lightColor);
    }
}

public sealed class MaxwellBox : ArsenalWeapon
{
    public override void SetDefaults() => Equip<MagneticPole>(DamageClass.Magic, 168, 18, mana: 12, rarity: ItemRarityID.Lime);
    public override bool AltFunctionUse(Player player) => true;
    public override void AddRecipes() => Works().Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        bool manual = player.altFunctionUse == 2;
        Vector2 aim = v.SafeNormalize(Vector2.UnitX);
        Vector2 point = pos + aim * Math.Min(650, pos.Distance(Main.MouseWorld));
        int positive = 0, negative = 0;
        bool near = false;
        Projectile oldestNegative = null;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.type != Item.shoot || p.ai[0] >= 2) continue;
            near |= p.WithinRange(point, 52) || p.WithinRange(Main.MouseWorld, 52);
            if (p.ai[0] == 0) { positive++; continue; }
            negative++;
            if (oldestNegative == null || p.timeLeft < oldestNegative.timeLeft) oldestNegative = p;
        }

        bool trigger = manual ? near : positive >= 2 && negative >= 2;
        if (MachineRules.Detonate(trigger, positive, negative))
        {
            bool soundAssigned = false;
            foreach (Projectile p in Main.ActiveProjectiles)
            {
                if (p.owner != player.whoAmI || p.type != Item.shoot || p.ai[0] >= 2) continue;
                p.ai[0] += 2;
                if (!soundAssigned && p.ai[0] == 2)
                {
                    p.ai[1] = 1;
                    soundAssigned = true;
                }
                p.netUpdate = true;
            }
            return;
        }
        int polarity = manual || positive > negative ? 1 : 0;
        if (polarity == 1 && MachineRules.ReplacePole(negative)) oldestNegative.Kill();
        // Holding the cursor still makes a compact cross instead of four superposed cores.
        if (!manual && near)
        {
            Vector2 normal = new(-aim.Y, aim.X);
            point += (polarity == 0 ? -normal : negative == 0 ? normal : -aim) * 78;
        }
        Projectile.NewProjectile(source, point, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI, polarity);
    }
}

public sealed class MagneticPole : ArsenalShot
{
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    public override void SetDefaults() => Setup(DamageClass.Magic, 34, MachineRules.PoleLife, 10);
    public override Color? GetAlpha(Color lightColor) => Projectile.ai[0] % 2 == 0 ? Color.OrangeRed : Color.Cyan;
    private Projectile first, second;
    private bool Burst => Projectile.ai[0] >= 2;

    private bool Touches(Projectile other, Rectangle box)
    {
        float distance = 0;
        return other is { active: true } && Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(),
            Projectile.Center, other.Center, Burst ? 100 : 22, ref distance);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        projHitbox.Intersects(targetHitbox) || Touches(first, targetHitbox) || Touches(second, targetHitbox);

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= Burst ? 2.5f : .65f;
        if (!Burst) modifiers.Knockback *= 0;
    }

    private void Pulse()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Burst || !Owner.active || Owner.dead ||
            !Owner.WithinRange(Projectile.Center, 900)) return;
        const float radius = 156;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.boss || npc.realLife >= 0 || npc.knockBackResist <= 0 || npc.friendly ||
                npc.type == NPCID.TargetDummy || !npc.WithinRange(Projectile.Center, radius) ||
                !npc.CanBeChasedBy() || !Collision.CanHitLine(Projectile.Center, 1, 1, npc.Center, 1, 1)) continue;
            Vector2 delta = Projectile.Center - npc.Center;
            float length = delta.Length();
            if (length < 2) continue;
            Vector2 axis = delta / length * (Projectile.ai[0] == 0 ? 1 : -1);
            float impulse = (1 - length / radius) * Math.Min(1, npc.knockBackResist) * 2.6f;
            float gain = Math.Min(impulse, 6 - Vector2.Dot(npc.velocity, axis));
            if (gain < .2f) continue;
            npc.velocity += axis * gain;
            npc.netUpdate = true;
        }
    }

    public override void AI()
    {
        if (!Owner.active || Owner.dead || Mine && !Owner.WithinRange(Projectile.Center, 900)) { Projectile.Kill(); return; }
        if (!Burst && Projectile.timeLeft % 15 == 0) Pulse();
        if (Burst && Projectile.width == 34)
        {
            Array.Clear(Projectile.localNPCImmunity);
            Projectile.Resize(240, 240);
            Projectile.timeLeft = 6;
            Projectile.ArmorPenetration = 35;
            if (Main.netMode != NetmodeID.Server && Projectile.ai[0] == 2 && Projectile.ai[1] == 1)
                Terraria.Audio.SoundEngine.PlaySound(SoundID.Item93, Projectile.Center);
        }
        first = second = null;
        if (Projectile.ai[0] % 2 != 0) return;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Projectile.owner && p.type == Type && p.ai[0] == Projectile.ai[0] + 1)
            {
                if (first == null) first = p;
                else { second = p; break; }
            }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        MagneticField.Draw(Projectile, first, second, Burst);
        return DrawCentered(lightColor);
    }
}
