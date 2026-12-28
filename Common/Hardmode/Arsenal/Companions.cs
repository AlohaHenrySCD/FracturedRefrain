using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.Arsenal;

public abstract class CompanionStaff : ArsenalWeapon
{
    public override void SetStaticDefaults() => ItemID.Sets.StaffMinionSlotsRequired[Type] = 1;

    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        player.AddBuff(Item.buffType, 2);
        Projectile.NewProjectile(source, player.Center, Vector2.Zero, Item.shoot, damage, kb, player.whoAmI);
    }
}

public sealed class TwinSpirits : CompanionStaff
{
    public override void SetDefaults()
    {
        Equip<TwinFish>(DamageClass.Summon, 46, 27, mana: 10, rarity: ItemRarityID.Pink);
        Item.buffType = ModContent.BuffType<TwinFishBuff>();
    }
    protected override void Fire(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 pos, Vector2 v, int damage, float kb)
    {
        var state = player.GetModPlayer<CoastPlayer>();
        player.AddBuff(Item.buffType, 2);
        int id = Projectile.NewProjectile(source, player.Center, Vector2.Zero, Item.shoot,
            damage, kb, player.whoAmI, 0, 0, state.Gold ? -1 : 1);
        if (id >= Main.maxProjectiles) return;
        Main.projectile[id].originalDamage = Item.damage;
        state.Gold = !state.Gold;
    }
    public override void AddRecipes() => Coast().AddIngredient<MarineCrystal>(2).Register();
}

public sealed class WarFactory : CompanionStaff
{
    public override void SetDefaults()
    {
        Equip<WarMachine>(DamageClass.Summon, MachineRules.FactoryDamage, 23, mana: 10, rarity: ItemRarityID.Lime);
        Item.buffType = ModContent.BuffType<WarMachineBuff>();
    }
    public override void AddRecipes() => Works().Register();
}

public sealed class AncientSwarm : CompanionStaff
{
    public override void SetDefaults()
    {
        Equip<AncientQueen>(DamageClass.Summon, 96, 25, mana: 10);
        Item.buffType = ModContent.BuffType<AncientQueenBuff>();
    }
    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.ChlorophyteBar, 8)
        .AddIngredient<AncientPollen>(5).AddCondition(Condition.DownedPlantera).AddTile(TileID.MythrilAnvil).Register();
}

public abstract class CompanionBuff : ModBuff
{
    protected abstract int Minion { get; }
    public override string LocalizationCategory => "Arsenal.Buffs";
    public override void SetStaticDefaults() => Main.buffNoSave[Type] = Main.buffNoTimeDisplay[Type] = true;

    public override void Update(Player player, ref int buffIndex)
    {
        if (player.ownedProjectileCounts[Minion] > 0) player.buffTime[buffIndex] = 18000;
        else player.DelBuff(buffIndex--);
    }
}

public sealed class TwinFishBuff : CompanionBuff
{
    protected override int Minion => ModContent.ProjectileType<TwinFish>();
}

public sealed class WarMachineBuff : CompanionBuff
{
    protected override int Minion => ModContent.ProjectileType<WarMachine>();
}

public sealed class AncientQueenBuff : CompanionBuff
{
    protected override int Minion => ModContent.ProjectileType<AncientQueen>();
}

public abstract class Companion : ArsenalShot
{
    protected abstract int Buff { get; }
    public override void SetStaticDefaults()
    {
        Main.projPet[Type] = true;
        ProjectileID.Sets.MinionSacrificable[Type] = true;
        ProjectileID.Sets.MinionTargettingFeature[Type] = true;
    }

    public override void SetDefaults()
    {
        Setup(DamageClass.Summon, 34, 3, 12);
        Projectile.minion = Projectile.netImportant = true;
        Projectile.minionSlots = 1;
    }

    public sealed override void AI()
    {
        if (!Owner.active || Owner.dead || Mine && !Owner.HasBuff(Buff))
        {
            Projectile.Kill();
            return;
        }
        Projectile.timeLeft = 3;
        if (Mine && !Projectile.WithinRange(Owner.Center, 1500))
        {
            Projectile.Center = Owner.Center;
            Projectile.netUpdate = true;
        }

        int tick = (int)Projectile.ai[0]++;
        if (Mine && tick % 12 == 0)
        {
            NPC target = Target(Owner.MinionAttackTargetNPC);
            if (target == null || !target.WithinRange(Owner.Center, 1000))
                target = ArsenalWeapon.Nearest(Owner.Center, 780);
            int id = (target?.whoAmI ?? -1) + 1;
            if (Projectile.ai[1] != id)
            {
                Projectile.ai[1] = id;
                Projectile.netUpdate = true;
            }
        }
        Attack(tick, Target((int)Projectile.ai[1] - 1));
    }

    protected abstract void Attack(int tick, NPC target);
    protected Vector2 Idle => Owner.Center + new Vector2(-Owner.direction * (50 + Projectile.minionPos * 30), -72);
}

public sealed class TwinFish : Companion
{
    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.localNPCHitCooldown = 19;
    }

    protected override int Buff => ModContent.BuffType<TwinFishBuff>();
    public override bool MinionContactDamage() => true;
    public override bool? CanDamage() => previousTarget > 0 ? null : false;
    private int crossings, previousTarget;
    private bool Blue => Projectile.ai[2] > 0;

    // Sign is color. Magnitude 1 means solo, otherwise partner network identity + 2.
    private Projectile Partner()
    {
        int id = (int)Math.Abs(Projectile.ai[2]) - 2;
        Projectile free = null;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.type != Type) continue;
            if (p.identity == id && p.ai[2] == (Blue ? -1 : 1) * (Projectile.identity + 2)) return p;
            if (p.ai[2] == -1) free = p;
        }
        if (!Mine) return null;
        crossings = 0;
        if (Blue && free != null)
        {
            Projectile.ai[2] = free.identity + 2;
            free.ai[2] = -Projectile.identity - 2;
            Projectile.netUpdate = free.netUpdate = true;
            return free;
        }
        if (id >= 0)
        {
            Projectile.ai[2] = Blue ? 1 : -1;
            Projectile.netUpdate = true;
        }
        return null;
    }

    protected override void Attack(int tick, NPC target)
    {
        Projectile partner = Partner();
        Projectile leader = Blue || partner == null ? Projectile : partner;
        int clock = (int)leader.ai[0];
        if (previousTarget != leader.ai[1]) crossings = 0;
        previousTarget = (int)leader.ai[1];
        target = Target(previousTarget - 1);
        if (target == null)
        {
            crossings = 0;
            Projectile.velocity = (Idle - Projectile.Center) * .24f;
            return;
        }
        int period = partner == null ? 33 : 25;
        float phase = (clock + (Blue ? 0 : 3)) * MathHelper.Pi / period;
        Vector2 offset = (clock * .042f + leader.identity).ToRotationVector2() *
            (MathF.Sin(phase) * (Blue ? 106 : -106));
        Projectile.velocity = (target.Center + offset - Projectile.Center) * .65f;
        if (Mine && Blue && partner != null && clock % period == 0 &&
            Projectile.WithinRange(target.Center, 90) && partner.WithinRange(target.Center, 110) &&
            CoastRules.Cross(ref crossings))
            Spawn<TidalVortex>(target.Center, Vector2.Zero, 2);
    }

    public override bool PreDraw(ref Color lightColor) =>
        DrawSideView(Blue ? Color.DeepSkyBlue : Color.Gold, Projectile.velocity.X);
}

public sealed class TidalVortex : ArsenalShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Arsenal/TidalWave";
    public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type] = true;
    public override void SetDefaults()
    {
        Setup(DamageClass.Summon, 112, 12);
        Projectile.penetrate = 4;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        WeaponLight.Ring(Projectile.Center, 112, Color.Cyan, Projectile.timeLeft / 12f);
        return DrawCentered(Color.Gold, rotation: Projectile.timeLeft * .5f, fitWidth: true);
    }
}

public sealed class WarMachine : Companion
{
    // The two drones are endpoints of the core's hitbox. They never allocate
    // projectiles, so promotion, sacrifice and buff removal cannot orphan them.
    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.localNPCHitCooldown = MachineRules.DroneInterval;
    }

    private Vector2 left, right;
    private bool drones, firing, sweeping;
    private ulong muzzleUntil;
    protected override int Buff => ModContent.BuffType<WarMachineBuff>();
    public override bool? CanDamage() => firing ? null : false;
    public override bool MinionContactDamage() => firing;

    private static bool Crosses(Rectangle box, Vector2 from, Vector2 to)
    {
        float distance = 0;
        return Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), from, to, 18, ref distance);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        firing && Crosses(targetHitbox, left, right);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (drones)
        {
            if (firing) FactorySalvo.DroneArc(left, right, Projectile.ai[0], sweeping);
            var sprite = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
            for (int side = 0; side < 2; side++)
                Main.EntitySpriteDraw(sprite, (side == 0 ? left : right) - Main.screenPosition, null,
                    Color.Cyan, 0, sprite.Size() * .5f, .42f, 0);
        }
        NPC target = Target((int)Projectile.ai[1] - 1);
        float facing = target != null ? target.Center.X - Projectile.Center.X : Owner.direction;
        DrawSideView(lightColor, facing);
        if (Projectile.scale >= 1 && Main.GameUpdateCount < muzzleUntil)
            FactorySalvo.Guns(Projectile, facing < 0 ? -1 : 1, (int)(muzzleUntil - Main.GameUpdateCount));
        return false;
    }

    protected override void Attack(int tick, NPC target)
    {
        drones = firing = sweeping = false;
        Projectile leader = Projectile;
        int modules = 0;
        foreach (Projectile p in Main.ActiveProjectiles)
        {
            if (p.owner != Projectile.owner || p.type != Type) continue;
            modules++;
            if (p.identity < leader.identity) leader = p;
        }
        if (leader != Projectile)
        {
            Vector2 mount = leader.Center + (tick * .04f + Projectile.minionPos * 2.4f).ToRotationVector2() * 42;
            Projectile.velocity = (mount - Projectile.Center) * .35f;
            Projectile.scale = .5f;
            return;
        }

        Projectile.scale = 1 + Math.Min(4, modules - 1) * .2f;
        Projectile.velocity = (Idle - Projectile.Center) * .18f;
        drones = MachineRules.Bees(modules, Projectile.active) == 2;
        firing = drones && target != null;
        if (drones)
        {
            Vector2 axis = (tick * .08f).ToRotationVector2();
            Vector2 center = target?.Center ?? Projectile.Center;
            left = center - axis * 108;
            right = center + axis * 108;
            if (Main.netMode != NetmodeID.Server)
                Dust.NewDustPerfect(Projectile.Center + axis * 52, DustID.Electric, Vector2.Zero).noGravity = true;
        }
        if (target == null) return;
        Vector2 aim = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX);
        if (tick % MachineRules.GunInterval == 0)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector2 muzzle = Projectile.Center + Vector2.UnitY * side * 14;
                Spawn<FactoryShell>(muzzle, (target.Center - muzzle).SafeNormalize(aim) * 24, MachineRules.Gun(modules));
            }
            // Keep the flash even if the rounds immediately hit or the target disappears.
            if (Main.netMode != NetmodeID.Server)
                muzzleUntil = Main.GameUpdateCount + FactorySalvo.FlashTicks;
        }
        if (!MachineRules.Salvo(modules)) return;
        sweeping = tick % MachineRules.SalvoInterval < 30;
        if (tick % MachineRules.SalvoInterval != 0) return;
        Spawn<FactoryRay>(Projectile.Center, aim, MachineRules.Ray, Projectile.identity, target.whoAmI);
        for (int i = -1; i <= 1; i++)
            Spawn<FactoryShell>(Projectile.Center, aim.RotatedBy(i * .52f) * 16, MachineRules.Cannon, target.whoAmI + 1);
    }
}

// Each sweep gets its own once-per-target hit list, independent of drone contact.
public sealed class FactoryRay : ArsenalShot
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Arsenal/FactoryShell";
    private Vector2 end;
    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.MinionShot[Type] = true;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
    }

    public override void SetDefaults() => Setup(DamageClass.Summon, 18, 30);
    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Projectile core = null;
        foreach (Projectile p in Main.ActiveProjectiles)
            if (p.owner == Projectile.owner && p.identity == Projectile.ai[0] && p.ModProjectile is WarMachine)
            {
                core = p;
                break;
            }
        if (core == null || !Owner.active || Owner.dead || Mine &&
            (!Owner.HasBuff<WarMachineBuff>() || !MachineRules.Salvo(Owner.ownedProjectileCounts[core.type])))
        {
            Projectile.Kill();
            return;
        }
        Projectile.Center = core.Center;
        Vector2 aim = Target((int)Projectile.ai[1]) is NPC target ?
            (target.Center - core.Center).SafeNormalize(Projectile.velocity) : Projectile.velocity;
        end = core.Center + aim.RotatedBy((15 - Projectile.timeLeft) * .035f) * 900;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, end, 18, ref distance);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server)
            FactorySalvo.Sweep(Projectile.Center, end, Projectile.timeLeft);
        return false;
    }
}

public sealed class FactoryShell : ArsenalShot
{
    public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type] = true;
    public override void SetDefaults() => Setup(DamageClass.Summon, 19, 65);
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        if (Projectile.ai[0] > 0 && Projectile.timeLeft > 55)
            FactorySalvo.Exhaust(Projectile);
        return DrawCentered(lightColor);
    }

    public override void AI()
    {
        if (Target((int)Projectile.ai[0] - 1) is NPC target && Projectile.timeLeft > 30)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 21, .15f);
        Face(DustID.Torch);
    }
}

public sealed class AncientQueen : Companion
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 wing = new(18, -12 + MathF.Sin(Projectile.ai[0] * 1.4f) * 6);
        ExpeditionDraw.Line(Projectile.Center, Projectile.Center + wing, 6, Color.Gold);
        ExpeditionDraw.Line(Projectile.Center, Projectile.Center + new Vector2(-wing.X, wing.Y), 6, Color.Gold);
        return DrawSideView(Color.LightGoldenrodYellow, Projectile.velocity.X);
    }

    protected override int Buff => ModContent.BuffType<AncientQueenBuff>();
    public override bool MinionContactDamage() => true;

    protected override void Attack(int tick, NPC target)
    {
        if (Projectile.ai[2] > 0)
        {
            int time = (int)--Projectile.ai[2];
            Projectile.velocity = (Idle - Projectile.Center) * .36f;
            if (target != null && time % 5 == 0 && time < 20)
                Spawn<AncientBee>(Projectile.Center, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 23, .48f, target.whoAmI);
            return;
        }
        int t = (tick + Projectile.minionPos * 11) % 48;
        if (target == null) Projectile.velocity = (Idle - Projectile.Center) * .15f;
        else if (t == 0 || t == 12) Projectile.velocity = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 31;
        else if (t >= 24)
            Projectile.velocity = (target.Center + new Vector2((Projectile.minionPos % 3 - 1) * 72, -190) - Projectile.Center) * .2f;
        if (target != null && t < 24 && Main.netMode != NetmodeID.Server)
        {
            Dust.NewDustPerfect(Projectile.Center, DustID.GoldFlame, -Projectile.velocity * .12f).noGravity = true;
            if (t % 12 == 0)
                for (int i = 0; i < 8; i++)
                    Dust.NewDustPerfect(Projectile.Center, DustID.GoldFlame,
                        (i * MathHelper.PiOver4).ToRotationVector2() * 4).noGravity = true;
        }
    }
}

public sealed class QueenCommand : ModPlayer
{
    private ulong nextVolley;

    public override void OnEnterWorld() => nextVolley = 0;

    public override void OnHitNPCWithProj(Projectile proj, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer || proj.owner != Player.whoAmI ||
            !ProjectileID.Sets.IsAWhip[proj.type] || target.friendly || target.CountsAsACritter ||
            damageDone <= 0 || Main.GameUpdateCount < nextVolley || !target.CanBeChasedBy()) return;
        foreach (Projectile queen in Main.ActiveProjectiles)
        {
            if (queen.owner != Player.whoAmI || queen.ModProjectile is not AncientQueen) continue;
            nextVolley = Main.GameUpdateCount + 60;
            Player.MinionAttackTargetNPC = target.whoAmI;
            queen.ai[1] = target.whoAmI + 1;
            queen.ai[2] = 25;
            queen.netUpdate = true;
        }
    }
}

public sealed class AncientBee : ArsenalShot
{
    // Only the original hit takes an ID from the slot. A delayed SyncProjectile
    // can create a fresh projectile, so even its first packet must carry the ID.
    private uint targetLife;

    private bool Matches(NPC target) => target != null && target.type == Projectile.ai[2] &&
        targetLife != 0 && targetLife == target.GetGlobalNPC<AncientVenom>().Life;

    public override void SetStaticDefaults() => ProjectileID.Sets.MinionShot[Type] = true;
    public override void SetDefaults()
    {
        Setup(DamageClass.Summon, 14, 52);
        Projectile.penetrate = 1;
        Projectile.ArmorPenetration = 12;
    }

    public override bool? CanDamage() => Projectile.ai[1] > 0 ? false : null;
    public override bool PreDraw(ref Color lightColor) =>
        Projectile.ai[1] == 0 && DrawSideView(Color.Gold, Projectile.velocity.X);

    public override void AI()
    {
        NPC target = Target((int)Projectile.ai[0]);
        if (Projectile.ai[1] > 0)
        {
            if (!Matches(target)) { Projectile.Kill(); return; }
            Projectile.Center = target.Center;
            target.GetGlobalNPC<AncientVenom>().Apply((int)Projectile.ai[1]);
            return;
        }
        Projectile.scale = .65f;
        if (target != null)
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 24, .24f);
        Face(DustID.GoldFlame);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine || target.friendly || target.CountsAsACritter ||
            target.GetGlobalNPC<AncientVenom>().Life == 0) return;
        foreach (Projectile mark in Main.ActiveProjectiles)
        {
            if (mark.owner != Projectile.owner || mark.type != Type || mark.ai[0] != target.whoAmI ||
                mark.ai[1] <= 0) continue;
            if (!((AncientBee)mark.ModProjectile).Matches(target))
            {
                mark.Kill();
                continue;
            }
            if (mark.ai[1] == 5 && mark.timeLeft > 120) return;
            mark.ai[1] = Math.Min(5, mark.ai[1] + 1);
            mark.timeLeft = 180;
            mark.netUpdate = true;
            return;
        }
        Spawn<AncientBee>(target.Center, Vector2.Zero, 0, target.whoAmI, 1, target.type);
    }

    public override void SendExtraAI(System.IO.BinaryWriter writer)
    {
        writer.Write((byte)Projectile.timeLeft);
        if (Projectile.ai[1] > 0) writer.Write(targetLife);
    }

    public override void ReceiveExtraAI(System.IO.BinaryReader reader)
    {
        // SyncProjectile has already copied the AI slots, but does not run OnSpawn.
        Projectile.netImportant = Projectile.ai[1] > 0;
        Projectile.timeLeft = reader.ReadByte();
        targetLife = Projectile.netImportant ? reader.ReadUInt32() : 0;
    }

    public override void OnSpawn(IEntitySource source)
    {
        Projectile.netImportant = Projectile.ai[1] > 0;
        if (!Projectile.netImportant) return;
        Projectile.timeLeft = 180;
        NPC target = Target((int)Projectile.ai[0]);
        if (target != null && target.type == Projectile.ai[2])
            targetLife = target.GetGlobalNPC<AncientVenom>().Life;
    }
}

public sealed class AncientVenom : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private static uint nextLife;
    private int stacks;
    private ulong expires;
    internal uint Life { get; private set; }

    public override void SetDefaults(NPC npc)
    {
        // Includes transforms. The normal spawn/transform SyncNPC carries this ID.
        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        do Life = System.Threading.Interlocked.Increment(ref nextLife);
        while (Life == 0);
    }

    public override void SendExtraAI(NPC npc, BitWriter bits, System.IO.BinaryWriter writer) =>
        writer.Write(Life);

    public override void ReceiveExtraAI(NPC npc, BitReader bits, System.IO.BinaryReader reader)
    {
        uint incoming = reader.ReadUInt32();
        if (Main.netMode != NetmodeID.MultiplayerClient || incoming == Life) return;
        // Do not roll back a reused slot on a stale snapshot. Compare across uint wrap.
        if (Life != 0 && incoming != 0 && unchecked((int)(incoming - Life)) < 0) return;
        // SyncNPC can replace a same-type NPC without rebuilding its globals.
        Life = incoming;
        stacks = 0;
        expires = 0;
    }

    internal void Apply(int count)
    {
        // Recompute from live marks each tick so a weaker mark cannot extend an expired stronger one.
        ulong until = Main.GameUpdateCount + 2;
        stacks = expires == until ? Math.Max(stacks, count) : count;
        expires = until;
    }
    public override void ResetEffects(NPC npc)
    {
        if (Main.GameUpdateCount >= expires) stacks = 0;
    }
    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers) =>
        modifiers.ArmorPenetration += stacks * 2;
    public override void UpdateLifeRegen(NPC npc, ref int damage)
    {
        if (stacks == 0) return;
        npc.lifeRegen = Math.Min(npc.lifeRegen, 0) - stacks * 20;
        damage = Math.Max(damage, stacks * 2);
    }
}
