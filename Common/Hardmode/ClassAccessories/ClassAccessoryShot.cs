using System;
using Microsoft.Xna.Framework;
using MonoMod.Cil;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace FracturedRefrain.Common.Hardmode.ClassAccessories;

// The attacker's client resolves these hits. This is provenance, not a change
// to projectile movement or AI, so peers never need a copy of the bookkeeping.
public sealed class ClassAccessoryShot : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    private Vector2? origin;
    private PaidCast cast;
    internal int CritHundredths { get; private set; }

    private static bool Mine(Projectile p) =>
        Main.netMode != NetmodeID.Server && p.owner == Main.myPlayer && p.owner < Main.maxPlayers;

    // These vanilla controllers call CheckMana from inside their AI. Attribute
    // payment to that specific controller before it spawns its children (the
    // Medusa ray even calls Damage synchronously inside its parent's AI).
    private static int PayingItem(int type) => type switch
    {
        ProjectileID.LaserMachinegun => ItemID.LaserMachinegun,
        ProjectileID.MedusaHead => ItemID.MedusaHead,
        ProjectileID.SoulDrain => ItemID.SoulDrain,
        ProjectileID.ChargedBlasterCannon => ItemID.ChargedBlasterCannon,
        ProjectileID.LastPrism => ItemID.LastPrism,
        _ => 0
    };

    public override bool PreAI(Projectile projectile)
    {
        int itemType = PayingItem(projectile.type);
        if (itemType != 0 && Mine(projectile))
        {
            Player owner = Main.player[projectile.owner];
            if (owner.HeldItem.type == itemType)
                owner.GetModPlayer<ClassAccessoryPlayer>().PayingController = projectile;
        }
        return true;
    }

    public override void PostAI(Projectile projectile)
    {
        if (PayingItem(projectile.type) != 0 && Mine(projectile))
            Main.player[projectile.owner].GetModPlayer<ClassAccessoryPlayer>().PayingController = null;
    }

    internal void Pay(Projectile projectile, int itemType, uint generation, int amount)
    {
        if (PayingItem(projectile.type) != itemType)
            return;
        // Prism beams persist. The charged blaster pays for a new volley at
        // each power step through tick 180, then maintains the same laser.
        bool sustained = projectile.type == ProjectileID.LastPrism ||
            (projectile.type == ProjectileID.ChargedBlasterCannon && projectile.ai[0] > 180);
        if (!sustained || cast?.Generation != generation)
            cast = new PaidCast(itemType, generation);
        cast.Add(amount);
    }

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (!Mine(projectile))
            return;
        Player owner = Main.player[projectile.owner];
        if (source is EntitySource_Parent { Entity: Projectile parent } && parent.owner == projectile.owner)
        {
            ClassAccessoryShot initial = parent.GetGlobalProjectile<ClassAccessoryShot>();
            origin = initial.origin;
            cast = initial.cast;
            return;
        }
        if (source is IEntitySource_WithStatsFromItem use && use.Player == owner)
        {
            if (use.Item.CountsAsClass(DamageClass.Ranged))
                origin = owner.Center;
            if (use.Item.CountsAsClass(DamageClass.Magic))
                cast = owner.GetModPlayer<ClassAccessoryPlayer>().FindCast(use.Item);
        }
        else if (projectile.CountsAsClass(DamageClass.Ranged))
            origin = owner.Center;
    }

    public override void ModifyHitNPC(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
    {
        CritHundredths = 0;
        if (!Mine(projectile) || !projectile.CountsAsClass(DamageClass.Ranged) || origin is not Vector2 start)
            return;
        int tier = Main.player[projectile.owner].GetModPlayer<ClassAccessoryPlayer>().Scope;
        if (tier == 0)
            return;

        // A penetrating shot gets a fresh distance for every target. The origin
        // stays fixed across recoil, ricochets and same-owner child projectiles.
        Vector2 contact = target.Hitbox.ClosestPointInRect(projectile.Center);
        float far = MathHelper.Clamp((Vector2.Distance(start, contact) - 128f) / 256f, 0f, 1f);
        float bonus = (tier + 3) * MathHelper.Lerp(.005f, .013f, far);
        modifiers.FinalDamage *= 1f + bonus;
        CritHundredths = (int)MathF.Round((tier + 3) * (200f - 100f * far));
    }

    public override void OnHitNPC(Projectile projectile, NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (!Mine(projectile) || !ClassAccessoryPlayer.ValidHit(target, damageDone))
            return;
        ClassAccessoryPlayer player = Main.player[projectile.owner].GetModPlayer<ClassAccessoryPlayer>();
        if (projectile.CountsAsClass(DamageClass.Melee))
            player.Warm(target);
        if (cast != null && projectile.CountsAsClass(DamageClass.Magic))
            player.Credit(cast);
        if (player.Scope == 3 && projectile.CountsAsClass(DamageClass.Ranged))
            target.GetGlobalNPC<ScopeLight>().Illuminate();
    }
}

// Keep Terraria's one crit roll. Only a scoped hit uses hundredths of a
// percentage point. No temporary mutations of Projectile.CritChance.
public sealed class ScopeCriticalRoll : ModSystem
{
    public override void Load()
    {
        if (!Main.dedServ)
            IL_Projectile.Damage += ChangeRoll;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            IL_Projectile.Damage -= ChangeRoll;
    }

    private void ChangeRoll(ILContext il)
    {
        ILCursor c = new(il);
        if (!c.TryGotoNext(MoveType.Before, i => i.MatchLdcI4(100),
            i => i.MatchCallvirt<UnifiedRandom>(nameof(UnifiedRandom.Next)),
            i => i.MatchLdarg(0), i => i.MatchCall<Projectile>("get_CritChance"),
            i => i.MatchBge(out _)))
        {
            Mod.Logger.Warn("Could not locate the ranged crit roll. Scope distance damage is still active.");
            return;
        }
        c.Index++;
        c.EmitLdarg(0);
        c.EmitDelegate<Func<int, Projectile, int>>((range, p) =>
            p.GetGlobalProjectile<ClassAccessoryShot>().CritHundredths > 0 ? 10000 : range);
        c.Index += 3; // Next, ldarg.0, get_CritChance
        c.EmitLdarg(0);
        c.EmitDelegate<Func<int, Projectile, int>>((chance, p) =>
        {
            int bonus = p.GetGlobalProjectile<ClassAccessoryShot>().CritHundredths;
            return bonus == 0 ? chance : Math.Clamp(chance, 0, 100) * 100 + bonus;
        });
    }
}

public sealed class ScopeLight : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private uint started;
    private bool active;

    internal void Illuminate()
    {
        started = Main.GameUpdateCount;
        active = true;
    }

    public override void PostAI(NPC npc)
    {
        if (!active || Main.netMode == NetmodeID.Server)
            return;
        if (unchecked(Main.GameUpdateCount - started) >= 180)
            active = false;
        else
            Lighting.AddLight(npc.Center, .42f, .65f, .95f);
    }
}
