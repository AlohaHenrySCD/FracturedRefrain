using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.Arsenal.ExpeditionDraw;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

internal enum MaskAttack { Claw, Curse, Raven, Pumpkin, King }

public sealed partial class WardrobePlayer
{
    private MasqueRules masque;
    private int mask = -1, strawTime;
    private NPC straw;
    private Arsenal.AnchorLife strawLife;

    private void ResetMasque()
    {
        mask = -1;
        masque.Reset();
        straw = null;
        strawLife = null;
        strawTime = 0;
    }

    private bool IsStrawTarget(NPC target) => Owner && Set == Suit.Masque && Variant == 2 &&
        strawTime > 0 && target == straw && target.active && target.GetGlobalNPC<Arsenal.AnchorLife>() == strawLife;

    private void UpdateMasque()
    {
        int next = Set == Suit.Masque ? Variant : -1;
        if (next != mask)
        {
            ResetMasque();
            mask = next;
            if (mask >= 0 && Main.netMode != NetmodeID.Server)
            {
                for (int i = 0; i < 24; i++)
                {
                    Vector2 ray = (MathHelper.TwoPi * i / 24).ToRotationVector2();
                    Dust.NewDustPerfect(Player.Center + 18 * ray, i % 2 == 0 ? DustID.GoldFlame : DustID.Shadowflame,
                        ray * 3).noGravity = true;
                }
                Notify("Mask" + mask);
            }
        }
        if (!Owner) return;
        masque.Tick();
        if (mask == 0)
        {
            Player.moveSpeed += .03f * masque.Stacks;
            Player.GetAttackSpeed(DamageClass.Melee) += .03f * masque.Stacks;
            Player.lifeRegen += masque.Stacks;
        }
        if (strawTime <= 0) return;
        if (!IsStrawTarget(straw) || !straw.CanBeChasedBy() || !Player.WithinRange(straw.Center, 1200))
        {
            strawTime = 0;
            return;
        }
        if (Main.GameUpdateCount % 6 == 0)
            Dust.NewDustPerfect(straw.Top - Vector2.UnitY * 8, DustID.GoldFlame, Vector2.Zero).noGravity = true;
        if (masque.Ready(90))
            for (int side = -1; side <= 1; side += 2)
                MaskShot(MaskAttack.Raven, Player.Center + new Vector2(-48 * Player.direction, -42 + side * 24),
                    new Vector2(-Player.direction * 4, side * 8), 72, straw);
        strawTime--;
    }

    public override void OnConsumeMana(Item item, int manaConsumed)
    {
        if (Owner && Set == Suit.Masque && Variant == 1 && manaConsumed > 0 && item.CountsAsClass(DamageClass.Magic))
            masque.Pay(manaConsumed);
    }

    private void MaskHit(NPC target, NPC.HitInfo hit, int damage, DamageClass school, Projectile shot)
    {
        if (!Owner || Set != Suit.Masque || Player.dead || damage <= 0 || target.friendly || target.CountsAsACritter) return;
        switch (Variant)
        {
            case 0 when school.CountsAsClass(DamageClass.Melee):
                int before = masque.Stacks;
                masque.Hunt();
                if (before < 5) CombatText.NewText(Player.Hitbox, Color.Crimson, masque.Stacks + "/5");
                break;
            case 1 when school.CountsAsClass(DamageClass.Magic):
                if (!masque.Cast(hit.Crit, out int refund)) return;
                MaskShot(MaskAttack.Curse, target.Center, Vector2.Zero, 108);
                refund = Math.Min(refund, Player.statManaMax2 - Player.statMana);
                if (refund > 0)
                {
                    Player.statMana += refund;
                    Player.ManaEffect(refund);
                }
                break;
            case 2 when school.CountsAsClass(DamageClass.Ranged):
                straw = target;
                strawLife = target.GetGlobalNPC<Arsenal.AnchorLife>();
                strawTime = 240;
                break;
            case 3 when shot != null:
                bool whip = ProjectileID.Sets.IsAWhip[shot.type];
                if (!whip && !shot.minion && !ProjectileID.Sets.MinionShot[shot.type]) return;
                if (!masque.Volley(whip)) return;
                Vector2 origin = Player.Center - Vector2.UnitY * 80;
                MaskShot(MaskAttack.King, origin, Vector2.Zero, 0);
                for (int i = -1; i <= 1; i++)
                    MaskShot(MaskAttack.Pumpkin, origin, new Vector2(i * 12, -6), 54, target);
                break;
        }
    }

    private void TryClaw(int before, int current)
    {
        if (Owner && Set == Suit.Masque && Variant == 0 && masque.Stacks == 5 &&
            Arsenal.MachineRules.Swing(before, current, Player.HeldItem.CountsAsClass(DamageClass.Melee), Player.HeldItem.damage) &&
            masque.Ready(24))
            MaskShot(MaskAttack.Claw, Player.Center,
                (Main.MouseWorld - Player.Center).SafeNormalize(Vector2.UnitX * Player.direction) * 18, 86);
    }

    private void MaskShot(MaskAttack attack, Vector2 at, Vector2 speed, int power, NPC target = null)
    {
        int damage = (int)Player.GetTotalDamage(MaskStrike.School(attack)).ApplyTo(power);
        Projectile.NewProjectile(Player.GetSource_Misc("Masquerade"), at, speed,
            ModContent.ProjectileType<MaskStrike>(), damage, 2, Player.whoAmI,
            (int)attack, target?.whoAmI ?? -1, target?.type ?? -1);
    }
}

public sealed class MaskStrike : WardrobeProjectile
{
    public override string Texture => "FracturedRefrain/Common/Hardmode/Wardrobe/OrbitingPearl";
    private MaskAttack Kind => (MaskAttack)Projectile.ai[0];
    internal bool HastePulse => initialized && Kind == MaskAttack.King && MasqueRules.Haste(Projectile.timeLeft);
    internal static DamageClass School(MaskAttack kind) => kind switch
    {
        MaskAttack.Claw => DamageClass.Melee,
        MaskAttack.Curse => DamageClass.Magic,
        MaskAttack.Raven => DamageClass.Ranged,
        _ => DamageClass.Summon
    };

    private Arsenal.AnchorLife trackedLife;
    private bool initialized;
    public override void OnSpawn(Terraria.DataStructures.IEntitySource source) => Initialize(received: false);

    private void Initialize(bool received)
    {
        initialized = true;
        if (Projectile.owner == Main.myPlayer && Kind is MaskAttack.Raven or MaskAttack.Pumpkin &&
            (uint)Projectile.ai[1] < Main.maxNPCs)
            trackedLife = Main.npc[(int)Projectile.ai[1]].GetGlobalNPC<Arsenal.AnchorLife>();
        Projectile.DamageType = School(Kind);
        Projectile.tileCollide = Kind == MaskAttack.Claw;
        Projectile.localNPCHitCooldown = -1;
        if (Kind is MaskAttack.Claw or MaskAttack.Curse)
        {
            Projectile.penetrate = -1;
            Projectile.ArmorPenetration = 24;
            var (size, offset) = MasqueRules.StrikeBounds(Kind == MaskAttack.Claw, Projectile.width, received);
            Projectile.position += new Vector2(offset);
            Projectile.width = Projectile.height = size;
            Projectile.timeLeft = Kind == MaskAttack.Claw ? 26 : 12;
        }
        if (Kind == MaskAttack.King)
        {
            Projectile.friendly = false;
            Projectile.timeLeft = 50;
        }
    }

    public override bool? CanDamage() => Kind == MaskAttack.King || Kind == MaskAttack.Curse && Projectile.timeLeft < 10 ? false : null;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Kind != MaskAttack.Curse) return null;
        Vector2 nearest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearest, Projectile.Center) <= 76 * 76;
    }

    public override bool? CanHitNPC(NPC target) =>
        Kind is MaskAttack.Raven or MaskAttack.Pumpkin && target.whoAmI != Projectile.ai[1] ? false : null;

    public override void AI()
    {
        if (!initialized) Initialize(received: true);
        if (Kind == MaskAttack.King)
        {
            Projectile.Center = Wearer.Center - Vector2.UnitY * 80;
            var gear = Wearer.GetModPlayer<WardrobePlayer>();
            if (Main.myPlayer == Projectile.owner && (gear.Set != Suit.Masque || gear.Variant != 3)) Projectile.Kill();
            return;
        }
        if (Kind is not (MaskAttack.Raven or MaskAttack.Pumpkin)) return;
        int slot = (int)Projectile.ai[1];
        NPC target = (uint)slot < Main.maxNPCs ? Main.npc[slot] : null;
        bool mine = Projectile.owner == Main.myPlayer;
        if (target == null || !target.CanBeChasedBy() || target.type != Projectile.ai[2] ||
            mine && target.GetGlobalNPC<Arsenal.AnchorLife>() != trackedLife)
        {
            // Only the shooter redirects pumpkins after a kill. Ravens stay bound to their mark.
            if (!mine) return;
            target = Kind == MaskAttack.Pumpkin ? Arsenal.ArsenalWeapon.Nearest(Projectile.Center, 720) : null;
            if (target == null)
            {
                Projectile.Kill();
                return;
            }
            trackedLife = target.GetGlobalNPC<Arsenal.AnchorLife>();
            Projectile.ai[1] = target.whoAmI;
            Projectile.ai[2] = target.type;
            Projectile.netUpdate = true;
        }
        Vector2 delta = target.Center - Projectile.Center;
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, delta.SafeNormalize(Vector2.UnitY) * 23, .32f);
        if (delta.LengthSquared() < 24 * 24) Projectile.velocity = delta;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Vector2 at = Projectile.Center;
        if (Kind == MaskAttack.Curse)
        {
            Ring(at, 76, Color.MediumPurple, 4);
            for (int i = 0; i < 5; i++)
                Line(at + (i * MathHelper.TwoPi / 5).ToRotationVector2() * 76,
                    at + ((i + 2) * MathHelper.TwoPi / 5).ToRotationVector2() * 76, 3, Color.Gold);
        }
        else if (Kind == MaskAttack.Claw)
        {
            Vector2 side = Projectile.velocity.RotatedBy(MathHelper.PiOver2);
            Line(at + side - Projectile.velocity, at, 6, Color.Crimson);
            Line(at - side - Projectile.velocity, at, 6, Color.Crimson);
        }
        else if (Kind == MaskAttack.Raven)
        {
            for (int i = -1; i <= 1; i += 2)
                Line(at, at + new Vector2(i * 13, -10), 5, Color.Goldenrod);
        }
        else
        {
            float size = Kind == MaskAttack.King ? 20 : 8;
            Ring(at, size, Color.OrangeRed, 5);
            Line(at - Vector2.UnitX * size, at + Vector2.UnitX * size, 3, Color.Gold);
        }
        return false;
    }
}
