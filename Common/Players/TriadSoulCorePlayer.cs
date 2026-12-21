using FracturedRefrain.Content.Projectiles.UndyingWyrms;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class TriadSoulCorePlayer : ModPlayer
{
    internal bool Equipped;
    private int cooldown, soul, swings, volleys;

    public override void ResetEffects() => Equipped = false;

    public override void PostUpdateEquips()
    {
        if (Equipped)
        {
            Player.GetDamage(DamageClass.Generic) += .12f;
            Player.wingTimeMax = (int)(Player.wingTimeMax * 1.12f);
        }
        if (Main.netMode != NetmodeID.MultiplayerClient && cooldown > 0)
            cooldown--;
    }

    // Vanilla synchronizes one primary shot from the item owner. Only its first server AI
    // tick counts as a use. Secondary shots are server owned, with the user in ai[2].
    internal bool ThirdSwing() => ++swings % 3 == 0;
    internal bool FourthVolley() => ++volleys % 4 == 0;

    internal void Resonate(NPC target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Equipped || cooldown != 0 ||
            !Player.active || Player.dead || target.friendly || target.lifeMax <= 5)
            return;
        cooldown = 210;
        Vector2 velocity = (target.Center - Player.Center).SafeNormalize(Vector2.UnitY) * 24;
        int damage = (int)Player.GetTotalDamage(DamageClass.Generic).ApplyTo(360);
        int id = Projectile.NewProjectile(Player.GetSource_OnHit(target), Player.Center, velocity,
            ModContent.ProjectileType<TriadResonanceBolt>(), damage, 4, Main.myPlayer, soul, target.whoAmI + 1, Player.whoAmI + 1);
        if ((uint)id < Main.maxProjectiles)
        {
            Main.projectile[id].CritChance = (int)Player.GetTotalCritChance(DamageClass.Generic);
            Main.projectile[id].ArmorPenetration = (int)Player.GetTotalArmorPenetration(DamageClass.Generic);
        }
        soul = (soul + 1) % 3;
    }
}

// ModPlayer.OnHitNPC only runs on the hitting client. Vanilla applies PlayerInteraction
// before the server's HitEffect for both melee and projectile strikes.
public sealed class TriadSoulHit : GlobalNPC
{
    public override void HitEffect(NPC npc, NPC.HitInfo hit)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || hit.Damage <= 0 || hit.InstantKill ||
            hit.DamageType == DamageClass.Default)
            return;
        int owner = npc.realLife >= 0 && npc.realLife < Main.maxNPCs
            ? Main.npc[npc.realLife].lastInteraction
            : npc.lastInteraction;
        if ((uint)owner < Main.maxPlayers)
            Main.player[owner].GetModPlayer<TriadSoulCorePlayer>().Resonate(npc);
    }
}

public abstract class WyrmPlayerShot : ModProjectile
{
    protected int User => Projectile.owner < Main.maxPlayers ? Projectile.owner : (int)Projectile.ai[2] - 1;

    protected void ApplyUserStats(int projId, DamageClass damageClass)
    {
        if ((uint)projId >= Main.maxProjectiles || (uint)User >= Main.maxPlayers)
            return;
        Player p = Main.player[User];
        if (!p.active)
            return;
        Main.projectile[projId].CritChance = (int)p.GetTotalCritChance(damageClass);
        Main.projectile[projId].ArmorPenetration = (int)p.GetTotalArmorPenetration(damageClass);
    }

    protected void Defaults(int size, int duration, DamageClass damageClass, int cooldown)
    {
        Projectile.width = Projectile.height = size;
        Projectile.timeLeft = duration;
        Projectile.friendly = Projectile.ignoreWater = Projectile.usesLocalNPCImmunity = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.localNPCHitCooldown = cooldown;
        Projectile.DamageType = damageClass;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (Main.netMode == NetmodeID.Server && Projectile.owner == Main.maxPlayers && (uint)User < Main.maxPlayers)
            target.PlayerInteraction(User);
    }

    protected void Strike(NPC target, int damage, float knockback, bool crit = false)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || (uint)User >= Main.maxPlayers || !Main.player[User].active)
            return;
        // Interaction must precede HitEffect and loot, including on lethal secondary hits.
        target.PlayerInteraction(User);
        target.SimpleStrikeNPC(damage, 0, crit, knockback, Projectile.DamageType, noPlayerInteraction: true);
    }

    protected NPC Nearest(Vector2 at, float range, int skip = -1)
    {
        NPC best = null;
        foreach (NPC n in Main.ActiveNPCs)
        {
            if (n.whoAmI == skip || !n.CanBeChasedBy(Projectile) || !n.WithinRange(at, range))
                continue;
            range = n.Distance(at);
            best = n;
        }
        return best;
    }

    protected void Glow(Color color)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Lighting.AddLight(Projectile.Center, color.ToVector3() * .5f);
        Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted, -Projectile.velocity * .07f,
            60, color, 1.15f).noGravity = true;
    }

    public override Color? GetAlpha(Color lightColor) => Color.White;
}
