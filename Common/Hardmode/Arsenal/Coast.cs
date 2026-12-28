using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.GameContent;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public sealed class TideChapter : ArsenalWeapon
{
    public override void SetDefaults()
    {
        Equip<TidalWave>(DamageClass.Melee, 134, 16, rarity: ItemRarityID.Pink);
        Item.noMelee = Item.noUseGraphic = true;
    }
    public override void AddRecipes()
    {
        Coast().AddIngredient<RefrainBlade>().Register();
        Coast().AddIngredient<TideSilk>(4).Register();
    }

    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player)
    {
        var state = player.GetModPlayer<CoastPlayer>();
        bool guard = player.altFunctionUse == 2;
        Item.useTime = Item.useAnimation = guard ? CoastRules.GuardWindow : state.Stage == 2 ? 24 : 16;
        return !guard || state.ParryLock == 0 && !player.immune &&
            Find(player.whoAmI, ModContent.ProjectileType<TideGuard>()) == null;
    }

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        if (player.altFunctionUse == 2)
        {
            Projectile.NewProjectile(source, pos, Vector2.Zero, ModContent.ProjectileType<TideGuard>(), damage, kb,
                player.whoAmI, v.ToRotation());
            return;
        }
        var state = player.GetModPlayer<CoastPlayer>();
        int stage = state.Stage;
        state.Stage = (stage + 1) % 3;
        state.Combo = 54;
        bool riposte = stage == 2 && state.Perfect;
        state.Perfect = false;
        Projectile.NewProjectile(source, pos, Vector2.Zero, Item.shoot, stage == 2 ? damage * 3 / 2 : damage,
            kb, player.whoAmI, riposte ? 4 : stage, v.ToRotation(), Math.Max(6, player.itemAnimationMax));
    }
}

public sealed class CoastPlayer : ModPlayer
{
    internal int Stage, Combo, ParryLock;
    internal bool Gold, Perfect;
    internal int Slide;
    private int swingTicks, swingSide;
    private ReelingHarpoon tether;

    internal void SwingFrom(ReelingHarpoon pin, Vector2 anchor, int side)
    {
        tether = pin;
        swingTicks = ReelingHarpoon.Tension;
        Vector2 radial = anchor - Player.MountedCenter;
        // With no steering, take the upward arc. Horizontal input picks the other side.
        float dot = side == 0 ? -radial.X : -radial.Y * side;
        swingSide = dot < 0 ? -1 : dot > 0 ? 1 : side == 0 ? Player.direction : side;
    }

    public override void PreUpdateMovement()
    {
        if (Player.whoAmI != Main.myPlayer) return;
        if (Player.mount.Active || Player.grappling[0] >= 0 || Player.CCed || Player.dead)
        {
            Slide = swingTicks = 0;
            tether = null;
            return;
        }
        if (ParryLock > CoastRules.Lockout - 3)
        {
            Player.velocity = Vector2.Zero;
            return;
        }
        if (Slide != 0)
        {
            int elapsed = CoastRules.Lockout - ParryLock - 3;
            Player.velocity.X = Slide * (14 - elapsed * 1.5f);
            if (elapsed >= 6) Slide = 0;
        }
        if (tether == null) return;
        if (swingTicks-- <= 0 || !tether.SwingPoint(out Vector2 anchor))
        {
            tether = null;
            return;
        }
        Vector2 radial = anchor - Player.MountedCenter;
        float distance = radial.Length();
        if (distance < 64) { tether = null; return; }
        Vector2 inward = radial / distance;
        Vector2 tangent = new(-inward.Y, inward.X);
        // Recompute the tangent as the player moves. Retain momentum on release.
        Player.velocity = tangent * (swingSide * 15) + inward * Math.Clamp((distance - 210) * .06f, -6, 7);
    }
    public override void UpdateDead()
    {
        Slide = swingTicks = Stage = Combo = ParryLock = 0;
        Perfect = false;
        tether = null;
    }
    public override void PostUpdate()
    {
        if (Combo > 0 && --Combo == 0)
        {
            Stage = 0;
            Perfect = false;
        }
        if (ParryLock > 0) ParryLock--;
    }
}

public sealed class TidalWave : ArsenalShot
{
    internal static Asset<Texture2D> BladeTexture { get; private set; }
    public override void Load()
    {
        if (!Main.dedServ)
            BladeTexture = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Arsenal/TideChapter");
    }
    public override void Unload() => BladeTexture = null;

    private bool Swing => Projectile.ai[2] > 0;
    // Swing kind 4 spends a perfect guard. In flight kind 4 is the returning wave,
    // and ai[2] is -1 for a perfect guard or 0 for a normal cast.
    private bool Heavy => Projectile.ai[0] is 2 or 4;
    private bool Wave => !Swing && Projectile.ai[0] != 3;
    internal Vector2 LaunchPoint { get; private set; }
    private Vector2 Edge => Projectile.rotation.ToRotationVector2();
    private float Reach => Heavy ? 126 : Projectile.ai[0] == 1 ? 114 : 108;
    private float Angle(float progress)
    {
        float aim = Projectile.ai[1];
        int side = MathF.Cos(aim) < 0 ? -1 : 1;
        float arc = Projectile.ai[0] switch
        {
            0 => MathHelper.SmoothStep(-1.28f, 1.12f, progress * 1.17f),
            1 => MathHelper.SmoothStep(1.12f, -1.45f, progress * 1.12f),
            _ => MathHelper.SmoothStep(-1.45f, 1.45f, (progress - .2f) / .64f)
        };
        return aim + side * arc;
    }
    public override void SetDefaults() => Setup(DamageClass.Melee, 36, 48);

    public override bool? CanHitNPC(NPC target) =>
        Wave && ReturnFlight.RepeatedSegment(Projectile, target) ? false : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Wave) ReturnFlight.Mark(Projectile, target);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Wave && Projectile.ai[0] == 4)
            modifiers.SourceDamage *= Projectile.ai[2] < 0 ? 1.35f : .7f;
    }

    private void Flow()
    {
        if (Projectile.timeLeft == 48)
        {
            LaunchPoint = Projectile.Center;
            if (!Heavy) Projectile.penetrate = 3;
        }
        Projectile.scale = Heavy ? 2 : 1.36f;
        int width = (int)(36 * Projectile.scale);
        if (Projectile.width != width) Projectile.Resize(width, width);
        int age = 48 - Projectile.timeLeft;
        if (age >= ReturnFlight.OutwardTicks && Projectile.ai[0] == 2)
        {
            Projectile.ai[0] = 4;
            Array.Clear(Projectile.localNPCImmunity);
            if (Mine) Projectile.netUpdate = true;
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item21 with { Pitch = .18f, Volume = .42f }, Projectile.Center);
        }
        if (Projectile.ai[0] == 4)
        {
            if (!ReturnFlight.Recall(Projectile, Owner, 36)) return;
        }
        else
        {
            if (age >= ReturnFlight.OutwardTicks) { Projectile.Kill(); return; }
            ReturnFlight.Guide(Projectile, Projectile.ai[1], Heavy ? .22f : .14f);
        }
        Face(DustID.Water);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Swing) return Projectile.ai[0] == 3 && Projectile.timeLeft > 45 ? false : null;
        // Sample between the last two poses so attack speed cannot skip thin targets.
        if (Vector2.DistanceSquared(Owner.MountedCenter, Vector2.Clamp(Owner.MountedCenter,
            targetHitbox.TopLeft(), targetHitbox.BottomRight())) > (Reach + 26) * (Reach + 26)) return false;
        float previous = Angle(Math.Max(0, 47 - Projectile.timeLeft) / (Projectile.ai[2] - 1));
        int steps = (int)MathF.Ceiling(MathF.Abs(Projectile.rotation - previous) * Reach / 22);
        for (int i = 0; i <= steps; i++)
        {
            float point = 0;
            Vector2 edge = MathHelper.Lerp(Projectile.rotation, previous, i / (float)Math.Max(1, steps)).ToRotationVector2();
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Owner.MountedCenter, Owner.MountedCenter + edge * Reach, 26, ref point)) return true;
        }
        return false;
    }

    public override void AI()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        if (Wave) { Flow(); return; }
        if (!Swing)
        {
            if (Projectile.timeLeft == 48) Projectile.penetrate = 6;
            if (Projectile.timeLeft > 45)
            {
                if (Projectile.timeLeft == 48 && Main.netMode != NetmodeID.Server)
                    SoundEngine.PlaySound(SoundID.Item37 with { Volume = .75f, Pitch = .32f }, Owner.Center);
                Projectile.Center = Owner.Center;
                Projectile.velocity = Vector2.Zero;
                return;
            }
            if (Projectile.timeLeft == 45)
                Projectile.velocity = Projectile.ai[1].ToRotationVector2() * 23;
            Projectile.scale = 2.7f;
            int size = (int)(36 * Projectile.scale);
            if (Projectile.width != size) Projectile.Resize(size, size);
            Face(DustID.Water);
            return;
        }
        float duration = Projectile.ai[2];
        float progress = (48 - Projectile.timeLeft) / (duration - 1);
        if (progress > 1) { Projectile.Kill(); return; }
        float aim = Projectile.ai[1];
        Projectile.rotation = Angle(progress);
        Projectile.Center = Owner.MountedCenter + Edge * (Reach - 24);
        if (Main.netMode != NetmodeID.Server)
            Owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, Projectile.rotation - MathHelper.PiOver2);
        if (48 - Projectile.timeLeft == (int)duration / 2)
        {
            if (Heavy && Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item71 with { Volume = .54f, Pitch = -.32f }, Projectile.Center);
            if (Mine)
            {
                Vector2 axis = aim.ToRotationVector2();
                Vector2 start = Owner.MountedCenter + axis * 72;
                Spawn<TidalWave>(start, axis * (Heavy ? 26 : 24), Heavy ? 1 : .8f,
                    Heavy ? 2 : Projectile.ai[0], ReturnFlight.Focus(start), Projectile.ai[0] == 4 ? -1 : 0);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (!Swing && Projectile.ai[0] == 3)
        {
            if (Projectile.timeLeft >= 45 || Projectile.velocity == Vector2.Zero)
            {
                TideBreak.Recoil(Projectile);
                return false;
            }
            TideBreak.Breach(Projectile);
            if (Projectile.ai[2] < 0 && Projectile.timeLeft >= 36 && Owner.active && !Owner.dead &&
                !Owner.mount.Active && Owner.grappling[0] < 0)
            {
                Vector2 foot = Owner.Bottom;
                Vector2 trail = foot - Vector2.UnitX * (Projectile.ai[2] == -1 ? -68 : 68);
                float fade = (Projectile.timeLeft - 35) / 10f;
                WeaponLight.Streak(trail, foot, 21, WeaponTrace.Surf, fade);
                WeaponLight.Streak(trail - Vector2.UnitY * 16, foot, 11, WeaponTrace.Frost, fade * .82f);
            }
            return DrawFlying(Color.White * .72f, Projectile.velocity);
        }
        if (Wave)
        {
            TideBreak.Undertow(Projectile);
            return DrawFlying(Color.Lerp(lightColor, Color.White, .55f), Projectile.velocity);
        }
        if (!BladeTexture.IsLoaded) return DrawCentered(lightColor);
        var blade = BladeTexture.Value;
        bool heavy = Heavy;
        Vector2 tip = Owner.MountedCenter + Edge * Reach;
        WeaponLight.Streak(Owner.MountedCenter + Edge * 18, tip, heavy ? 32 : 19, WeaponTrace.Surf, .55f);
        Main.EntitySpriteDraw(blade, Owner.MountedCenter - Main.screenPosition, null, Color.Lerp(lightColor, Color.White, .5f),
            Projectile.rotation + MathHelper.PiOver4, new Vector2(0, blade.Height), Reach * .707f / blade.Width, 0);
        if (heavy) WeaponLight.Star(tip, 66, WeaponTrace.Brass,
            Math.Max(0, 1 - MathF.Abs((47 - Projectile.timeLeft) / Projectile.ai[2] - .5f) * 7), Projectile.rotation);
        return DrawCentered(Color.LightCyan);
    }
}

public sealed class TideGuard : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Melee, 24, CoastRules.GuardCooldown);
    public override bool? CanDamage() => false;
    public override void AI()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        Projectile.Center = Owner.Center + Projectile.ai[0].ToRotationVector2() * 35;
        Projectile.hide = !CoastRules.CanParry(Projectile.timeLeft, false, 0);
    }

    public override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        // The guard survives a miss as a hidden cooldown. Only draw its runoff.
        if (Main.netMode != NetmodeID.Server && Projectile.hide && TideBreak.Draining(Projectile))
            behindProjectiles.Add(index);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Projectile.timeLeft == CoastRules.GuardCooldown) return false;
        TideBreak.Guard(Projectile);
        if (Projectile.hide) return false;
        if (Projectile.timeLeft >= CoastRules.GuardCooldown - 6)
            WeaponLight.Star(Projectile.Center, 48, WeaponTrace.Brass, .78f, Projectile.ai[0]);
        return DrawCentered(Color.White, rotation: Projectile.ai[0]);
    }

    public bool Block()
    {
        var state = Owner.GetModPlayer<CoastPlayer>();
        if (!Mine || Owner.HeldItem.ModItem is not TideChapter ||
            !CoastRules.CanParry(Projectile.timeLeft, Owner.immune, state.ParryLock)) return false;
        state.ParryLock = CoastRules.Lockout;
        Vector2 aim = (Main.MouseWorld - Owner.Center).SafeNormalize(Projectile.ai[0].ToRotationVector2());
        bool precise = Projectile.timeLeft > CoastRules.GuardCooldown - 6;
        if (precise)
        {
            state.Stage = 2;
            state.Perfect = true;
            state.Combo = 54;
            int side = (Owner.controlRight ? 1 : 0) - (Owner.controlLeft ? 1 : 0);
            state.Slide = side != 0 ? side : aim.X < 0 ? 1 : -1;
            if (Main.netMode != NetmodeID.Server)
                WeaponImpact.Emit(Projectile.Center, aim, WeaponTrace.Brass, true, true);
        }
        // Counter ai[2]: ordinary 0, perfect slide left -1 or right -2.
        Spawn<TidalWave>(Owner.Center, Vector2.Zero, 4, 3, aim.ToRotation(),
            precise ? state.Slide < 0 ? -1 : -2 : 0);
        Owner.immune = true;
        Owner.SetImmuneTimeForAllTypes(CoastRules.Immunity);
        Projectile.Kill();
        return true;
    }
}

public sealed class LeviathanHarpoon : ArsenalWeapon
{
    public override void SetDefaults()
    {
        Equip<ReelingHarpoon>(DamageClass.Ranged, 108, 18, 26, rarity: ItemRarityID.Pink);
        Item.UseSound = SoundID.Item11 with { Pitch = -.36f, Volume = .68f };
    }
    public override void AddRecipes() => Coast().AddIngredient<WreckBrass>(2).Register();
    public override bool AltFunctionUse(Player player) => true;
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        if (player.altFunctionUse != 2)
        {
            Projectile.NewProjectile(source, pos, v, Item.shoot, damage, kb, player.whoAmI, -1);
            return;
        }
        ReelingHarpoon pivot = null;
        Vector2 anchor = default;
        float nearest = float.MaxValue;
        bool reeled = false;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != player.whoAmI || p.ModProjectile is not ReelingHarpoon pin || !pin.Reel()) continue;
            reeled = true;
            if (!pin.SwingPoint(out Vector2 point)) continue;
            float dist = Vector2.DistanceSquared(point, Main.MouseWorld);
            if (dist >= nearest) continue;
            nearest = dist;
            pivot = pin;
            anchor = point;
        }
        if (!reeled || player.mount.Active || player.grappling[0] >= 0 || player.CCed) return;
        int side = (player.controlRight ? 1 : 0) - (player.controlLeft ? 1 : 0);
        if (pivot != null)
        {
            player.GetModPlayer<CoastPlayer>().SwingFrom(pivot, anchor, side);
            return;
        }
        player.velocity = side == 0 ? -v.SafeNormalize(Vector2.UnitX * player.direction) * 14 :
            new Vector2(side * 14, player.velocity.Y * .35f);
    }
}

// SetDefaults creates a fresh instance even when a slot is reused by the same NPC type.
public sealed class AnchorLife : GlobalNPC
{
    public override bool InstancePerEntity => true;
}

public sealed class ReelingHarpoon : ArsenalShot
{
    private static Asset<Texture2D> chain;
    internal const int Tension = 12;
    private uint life, rootLife;
    private bool reeling, startedReel;
    private bool Pinned => Projectile.ai[0] >= 0;
    private bool Jet => Projectile.ai[0] == -2;
    private bool Through => Projectile.ai[0] == -3;
    private static int Root(NPC n) => n.realLife >= 0 ? n.realLife : n.whoAmI;
    private static bool Heavy(NPC n) => n.boss || n.realLife >= 0 || n.knockBackResist <= 0 ||
        n.width >= 80 || n.height >= 100;
    // The eye at (5,7) sits 12 pixels behind the centre of the 34x14 sprite.
    internal Vector2 ChainEye => Projectile.Center - Projectile.rotation.ToRotationVector2() * (12 * Projectile.scale);
    public override void Load()
    {
        if (!Main.dedServ)
            chain = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Foundry/FactoryChain");
    }
    public override void Unload() => chain = null;
    public override void SetDefaults()
    {
        Setup(DamageClass.Ranged, 22, 80, tiles: true);
        Projectile.ArmorPenetration = 16;
        Projectile.netImportant = true;
    }
    public override bool? CanDamage() => Pinned ? false : null;
    public override bool? CanHitNPC(NPC target)
    {
        if (!Projectile.active || Pinned) return false;
        if (Through && Root(target) == Projectile.ai[1]) return false;
        if (Jet && Root(target) + 1 == Projectile.ai[1]) return false;
        return (Through || Jet) && Root(target) + 1 == Projectile.ai[2] ? false : null;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || Pinned) return;
        if (Through || Jet)
        {
            if (Jet) Projectile.ai[1] = Projectile.ai[2];
            Projectile.ai[2] = Root(target) + 1;
            Projectile.netUpdate = true;
            return;
        }
        // The barb stays behind, while the head can pierce two more health pools.
        Spawn<ReelingHarpoon>(Projectile.Center, Projectile.velocity, .55f, -3, Root(target));
        if (target.life <= 0 || (uint)Root(target) >= Main.maxNPCs) { Projectile.Kill(); return; }
        life = target.GetGlobalNPC<AncientVenom>().Life;
        rootLife = Main.npc[Root(target)].GetGlobalNPC<AncientVenom>().Life;
        if (life == 0 || rootLife == 0) { Projectile.Kill(); return; }
        int count = 0;
        Projectile oldest = null;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Projectile.owner && p.ModProjectile is ReelingHarpoon other && other.Pinned)
            {
                if (!other.Valid()) { p.Kill(); continue; }
                count++;
                if (!other.reeling && (oldest == null || p.timeLeft < oldest.timeLeft)) oldest = p;
            }
        if (CoastRules.ReplaceAnchor(count))
        {
            // A late shot still pierces but cannot cancel three pending manual jets.
            if (oldest == null) { Projectile.Kill(); return; }
            ((ReelingHarpoon)oldest.ModProjectile).Vent(1);
            oldest.Kill();
        }
        Projectile.ai[0] = target.whoAmI;
        Projectile.ai[1] = target.type;
        Projectile.ai[2] = target.realLife + 1;
        Projectile.velocity = Vector2.Zero;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 600;
        Projectile.netUpdate = true;
        if (!Valid()) Projectile.Kill();
    }

    public override void SendExtraAI(System.IO.BinaryWriter writer)
    {
        writer.Write((short)Projectile.timeLeft);
        if (!Pinned) return;
        writer.Write(life);
        writer.Write(rootLife);
        writer.Write(reeling);
    }
    public override void ReceiveExtraAI(System.IO.BinaryReader reader)
    {
        Projectile.timeLeft = reader.ReadInt16();
        if (!Pinned) return;
        life = reader.ReadUInt32();
        rootLife = reader.ReadUInt32();
        reeling = reader.ReadBoolean();
        Projectile.tileCollide = false;
    }

    private bool Valid()
    {
        NPC n = Target((int)Projectile.ai[0]);
        if (n == null || n.life <= 0 || n.type != Projectile.ai[1] || n.realLife + 1 != Projectile.ai[2]) return false;
        if (n.realLife >= Main.maxNPCs) return false;
        NPC root = n.realLife < 0 ? n : Main.npc[n.realLife];
        if (!root.active || root.life <= 0) return false;
        return life != 0 && rootLife != 0 && life == n.GetGlobalNPC<AncientVenom>().Life &&
            rootLife == root.GetGlobalNPC<AncientVenom>().Life;
    }

    internal bool Reel()
    {
        if (!Mine || reeling || !Pinned || !Valid()) return false;
        reeling = true;
        Projectile.timeLeft = Tension;
        Projectile.netUpdate = true;
        return true;
    }

    private void Vent(float strength) =>
        Spawn<ReelingHarpoon>(Main.npc[(int)Projectile.ai[0]].Center, -Vector2.UnitY * 5, strength, -2);

    internal bool SwingPoint(out Vector2 anchor)
    {
        anchor = default;
        if (!Projectile.active || Projectile.ModProjectile != this || !reeling || !Pinned || !Valid()) return false;
        NPC n = Main.npc[(int)Projectile.ai[0]];
        anchor = n.Center;
        return Heavy(n) && Owner.WithinRange(anchor, 1400) && !Owner.WithinRange(anchor, 64) &&
            Collision.CanHitLine(Owner.Center, 1, 1, anchor, 1, 1);
    }

    private void Pull(NPC n)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Heavy(n) || n.friendly ||
            n.CountsAsACritter || n.townNPC || n.dontTakeDamage || n.type == NPCID.TargetDummy ||
            Owner.HeldItem.ModItem is not LeviathanHarpoon || Owner.CCed ||
            !Owner.WithinRange(n.Center, 1400) || Owner.WithinRange(n.Center, 100) ||
            !Collision.CanHitLine(n.Center, 1, 1, Owner.Center, 1, 1)) return;
        float speed = Math.Min(13, (n.Distance(Owner.Center) - 80) / 10);
        n.velocity = n.DirectionTo(Owner.Center) * speed - Vector2.UnitY * 2;
        n.netUpdate = true;
    }

    public override void AI()
    {
        if (Through && Projectile.penetrate == -1)
        {
            Projectile.penetrate = 2;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 18);
        }
        if (Jet && Projectile.tileCollide)
        {
            Projectile.tileCollide = false;
            Projectile.Resize(54, 112);
            if (Projectile.penetrate == -1) Projectile.penetrate = 3;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 10);
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item21 with { Pitch = -.24f, Volume = .45f }, Projectile.Center);
        }
        if (!Pinned) { Face(DustID.Water); return; }
        if (!Owner.active || Owner.dead || !Valid())
        {
            if (Mine || !Owner.active) Projectile.Kill();
            return;
        }
        Projectile.tileCollide = false;
        NPC target = Main.npc[(int)Projectile.ai[0]];
        int rank = 0, total = 0;
        bool firstReeling = true;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.type != Type || p.ai[0] != Projectile.ai[0]) continue;
            total++;
            if (p.identity >= Projectile.identity) continue;
            rank++;
            if (p.ModProjectile is ReelingHarpoon pin && pin.reeling) firstReeling = false;
        }
        if (reeling && !startedReel && Projectile.timeLeft is > 0 and <= Tension)
        {
            startedReel = true;
            if (firstReeling)
            {
                Pull(target);
                if (Main.netMode != NetmodeID.Server)
                    SoundEngine.PlaySound(SoundID.Item37 with { Pitch = -.4f, Volume = .45f }, target.Center);
            }
        }
        if (reeling && Mine && Projectile.timeLeft == 1) Vent(2.5f);
        Vector2 normal = (target.Center - Owner.Center).SafeNormalize(Vector2.UnitX);
        Projectile.Center = target.Center + new Vector2(-normal.Y, normal.X) *
            ((rank - (total - 1) * .5f) * Math.Min(16, target.width * .35f));
        Projectile.rotation = (Projectile.Center - Owner.Center).ToRotation();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Jet)
        {
            float fade = Projectile.timeLeft / 10f;
            WeaponLight.Beam(Projectile.Bottom, Projectile.Top, 54, WeaponTrace.Surf, .68f * fade);
            for (int side = -1; side <= 1; side += 2)
                WeaponLight.Streak(Projectile.Bottom + Vector2.UnitX * (side * 7),
                    Projectile.Top + Vector2.UnitX * (side * (24 - 16 * fade)), 26, WeaponTrace.Frost, fade);
            WeaponLight.Ring(Projectile.Bottom, 94 - 64 * fade, WeaponTrace.Frost, .8f * fade, .33f);
            return false;
        }
        if (!Pinned)
        {
            WeaponLight.Streak(Projectile.Center - Projectile.velocity * 3, Projectile.Center, 12,
                Through ? WeaponTrace.Frost : WeaponTrace.Brass, .6f);
            return DrawFlying(Through ? Color.LightCyan : Color.White, Projectile.velocity);
        }
        if (!chain.IsLoaded || !Valid()) return false;
        Vector2 eye = ChainEye;
        Vector2 offset = eye - Owner.MountedCenter;
        var link = chain.Value;
        float length = offset.Length();
        if (length > 1600) return DrawCentered(Color.LightCyan);
        float load = reeling ? 1 - Math.Clamp(Projectile.timeLeft / (float)Tension, 0, 1) : 0;
        float sag = Math.Min(18, length * .06f) * Math.Max(0, 1 - load * 3);
        int count = Math.Clamp((int)MathF.Round(length / link.Width), 1, 100);
        Vector2 previous = eye;
        for (int i = 1; i <= count; i++)
        {
            float t = i / (float)count;
            Vector2 next = eye - offset * t + Vector2.UnitY * (4 * t * (1 - t) * sag);
            Vector2 span = next - previous;
            Main.EntitySpriteDraw(link, (next + previous) * .5f - Main.screenPosition, null,
                Color.Lerp(Color.LightCyan, Color.Gold, load), (-span).ToRotation(), link.Size() * .5f,
                new Vector2(span.Length() / link.Width, 1), 0);
            previous = next;
        }
        if (reeling)
        {
            Vector2 surge = Vector2.Lerp(Owner.MountedCenter, eye, load);
            WeaponLight.Streak(surge - offset * Math.Min(.26f, load), surge, 22, WeaponTrace.Brass, .78f);
            WeaponLight.Star(eye, 30 + 42 * load, WeaponTrace.Frost, load, Projectile.rotation);
        }
        return base.PreDraw(ref lightColor);
    }
}

public class PolarFuneral : ArsenalWeapon
{
    public override void SetStaticDefaults() => Item.staff[Type] = true;
    public override void SetDefaults() => Equip<GlacialFork>(DamageClass.Magic, 96, 32, 18, 13, rarity: ItemRarityID.Pink);
    public override void AddRecipes() => Coast().AddIngredient<FrostFork>().Register();
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        Vector2 delta = Main.MouseWorld - pos;
        float speed = Math.Max(1, v.Length());
        int ticks = Math.Clamp((int)MathF.Ceiling(delta.Length() / speed), 3, 54);
        Vector2 step = delta.SafeNormalize(Vector2.UnitX) * Math.Min(speed, delta.Length() / ticks);
        const int width = 1;
        var volley = new GlacialFork.Volley();
        for (int i = -width; i <= width; i++)
        {
            int id = Projectile.NewProjectile(source, pos, step, Item.shoot, damage, kb, player.whoAmI,
                i, 0, ticks);
            if (id < Main.maxProjectiles && Main.projectile[id].ModProjectile is GlacialFork fork)
                fork.Cast = volley;
        }
    }
}

public sealed class GlacialFork : ArsenalShot
{
    // Positive ai[2] is a converging fork, -1 a shard, -2/-3 a right/left breach.
    private const int Flight = 20;
    private bool Whale => Projectile.ai[2] <= -2;
    private Vector2 Landing => new(Projectile.ai[0], Projectile.ai[1]);
    private int Side => Projectile.ai[2] == -2 ? 1 : -1;
    public override bool ShouldUpdatePosition() => !Whale;

    public override void SetDefaults()
    {
        Setup(DamageClass.Magic, 18, 55, tiles: true);
        Projectile.penetrate = 1;
    }
    // Only the firing player starts a breach. All forks of one cast share its latch.
    internal sealed class Volley { internal bool Spent; }
    internal Volley Cast;
    private Vector2 step;

    public override void AI()
    {
        if (Whale)
        {
            Breach();
            return;
        }
        if (Projectile.ai[2] < 0)
        {
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 24);
            Projectile.tileCollide = false;
            NPC n = ArsenalWeapon.Nearest(Projectile.Center, 300);
            if (n != null)
                Projectile.velocity = Vector2.Lerp(Projectile.velocity,
                    (n.Center - Projectile.Center).SafeNormalize(Vector2.UnitY) * 16, .32f);
        }
        else
        {
            int age = 55 - Projectile.timeLeft;
            if (age == 0) step = Projectile.velocity;
            float ticks = Projectile.ai[2];
            if (age >= ticks) { Erupt(Projectile.Center); Projectile.Kill(); return; }
            float angle = MathHelper.Pi / ticks;
            float bend = MathF.Sin((age + 1) * angle) - MathF.Sin(age * angle);
            Projectile.velocity = step + new Vector2(-step.Y, step.X) *
                (Projectile.ai[0] * Math.Min(4, ticks * .18f) * bend);
        }
        Face(DustID.IceTorch);
    }

    public override bool? CanHitNPC(NPC target) =>
        Whale && (uint)target.realLife < Main.maxNPCs && Projectile.localNPCImmunity[target.realLife] != 0
            ? false : null;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Whale && (uint)target.realLife < Main.maxNPCs)
            Projectile.localNPCImmunity[target.realLife] = -1;
        else if (Projectile.ai[2] > 0)
            Erupt(target.Center);
    }

    private void Erupt(Vector2 point)
    {
        if (!Mine || Cast == null || Cast.Spent) return;
        Cast.Spent = true;
        int side = step.X < 0 ? -1 : 1;
        Spawn<GlacialFork>(point - Vector2.UnitX * (side * 128), Vector2.Zero,
            1, point.X, point.Y, side > 0 ? -2 : -3);
    }

    private void Breach()
    {
        if (!Owner.active || Owner.dead) { Projectile.Kill(); return; }
        if (Projectile.timeLeft == 55)
        {
            Projectile.timeLeft = Flight;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.Resize(100, 100);
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -.45f, Volume = .52f }, Projectile.Center);
        }
        // A fixed landing point keeps the storm, the swept body and the peak in register.
        float t = 1 - (Projectile.timeLeft - 1) / (float)Flight;
        Projectile.Center = Landing + new Vector2((t - 1) * 128 * Side, -432 * t * (1 - t));
        Projectile.rotation = new Vector2(128 * Side, 432 * (2 * t - 1)).ToRotation();
        if (Projectile.timeLeft != 1) return;
        Spawn<Iceberg>(Landing + Vector2.UnitY * 80, -Vector2.UnitY * 10, 1.3f, Side);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!Whale) return null;
        float point = 0;
        Vector2 spine = Projectile.rotation.ToRotationVector2() * 36;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - spine, Projectile.Center + spine, 52, ref point);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (!Whale) return DrawFlying(Color.Lerp(lightColor, Color.White, .46f), Projectile.velocity);
        if (Projectile.timeLeft > Flight) return false;
        PolarWake.Snow(Landing, Flight - Projectile.timeLeft, Side, .83f);
        PolarWake.Whale(Projectile, Side, Flight - Projectile.timeLeft);
        return false;
    }
}

public sealed class Iceberg : ArsenalShot
{
    public override void SetDefaults() => Setup(DamageClass.Magic, 70, 26);
    // All five peaks share one immunity table and one shard burst. Grow the
    // flanks from the same foot as the central peak, one pair at a time.
    private Rectangle Flank(int lane)
    {
        int rank = Math.Abs(lane);
        int age = 26 - Projectile.timeLeft - rank * 4;
        int height = Math.Clamp(age * 14, 0, rank == 1 ? 92 : 64);
        int x = (int)Projectile.Center.X + Math.Sign(lane) * (rank == 1 ? 54 : 92);
        int width = rank == 1 ? 42 : 34;
        return new Rectangle(x - width / 2, (int)Projectile.Bottom.Y - height, width, height);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (projHitbox.Intersects(targetHitbox)) return true;
        for (int lane = -2; lane <= 2; lane++)
        {
            if (lane == 0) continue;
            Rectangle flank = Flank(lane);
            if (flank.Height > 0 && flank.Intersects(targetHitbox)) return true;
        }
        return false;
    }

    public override bool? CanHitNPC(NPC target) =>
        (uint)target.realLife < Main.maxNPCs && Projectile.localNPCImmunity[target.realLife] != 0
            ? false : null;
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if ((uint)target.realLife < Main.maxNPCs)
            Projectile.localNPCImmunity[target.realLife] = -1;
    }
    public override void AI()
    {
        if (Projectile.timeLeft == 26)
        {
            Projectile.Resize(70, 128);
            if (Main.netMode != NetmodeID.Server)
            {
                SoundEngine.PlaySound(SoundID.Item28 with { Volume = .48f, Pitch = -.3f }, Projectile.Center);
                WeaponImpact.Emit(Projectile.Center - Vector2.UnitY * 80, Projectile.velocity, WeaponTrace.Frost, true, true);
            }
        }
        if (Projectile.timeLeft <= 18) Projectile.velocity = Vector2.Zero;
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Projectile.Center, .18f, .55f, .7f);
    }

    public override void OnKill(int timeLeft)
    {
        // Transfer roughly one cast's worth of damage from the shards to the whale.
        const int count = 6;
        for (int i = 0; i < count; i++)
            Spawn<GlacialFork>(Projectile.Center, (i * MathHelper.TwoPi / count).ToRotationVector2() * 10,
                .19f, 0, 0, -1);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        PolarWake.Snow(Projectile.Center - Vector2.UnitY * Math.Max(0, Projectile.timeLeft - 18) * 10,
            46 - Projectile.timeLeft, Projectile.ai[0] < 0 ? -1 : 1, Math.Min(.8f, Projectile.timeLeft / 16f));
        var ice = TextureAssets.Projectile[Type].Value;
        Rectangle peak = new(2, 0, ice.Width - 4, ice.Height);
        for (int lane = -2; lane <= 2; lane++)
        {
            if (lane == 0) continue;
            Rectangle flank = Flank(lane);
            if (flank.Height == 0) continue;
            Main.EntitySpriteDraw(ice, flank.TopLeft() - Main.screenPosition, peak,
                Color.Lerp(Color.White, Color.SkyBlue, .23f * Math.Abs(lane)) * .75f, 0,
                Vector2.Zero, flank.Size() / peak.Size(), lane < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
        }
        Main.EntitySpriteDraw(ice, Projectile.Bottom - Main.screenPosition, peak, Color.White * .84f, 0,
            new Vector2(peak.Width * .5f, peak.Height), Projectile.Size / peak.Size(), 0);
        return false;
    }
}
