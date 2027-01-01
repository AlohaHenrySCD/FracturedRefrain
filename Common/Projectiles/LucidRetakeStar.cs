using System;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Projectiles;

/// <summary>A paper reply. Its wire damage is always zero. Only the authority can bind a strike.</summary>
public sealed class LucidRetakeStar : ModProjectile
{
    private Player _caster;
    private NPC _target;
    private int _targetType;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.PaperAirplaneA}";

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 18;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.timeLeft = 18;
        Projectile.penetrate = -1;
        Projectile.scale = 1.35f;
    }

    public override bool? CanDamage() => false;
    public override bool CanHitPvp(Player target) => false;
    public override bool CanHitPlayer(Player target) => false;
    public override Color? GetAlpha(Color lightColor) => Color.White;

    internal static void Launch(Player player, NPC target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int slot = Projectile.NewProjectile(player.GetSource_Misc("LucidRetake"), player.Center, Vector2.Zero,
            ModContent.ProjectileType<LucidRetakeStar>(), 0, 0f, Main.myPlayer, target.whoAmI, target.type);
        if ((uint)slot >= Main.maxProjectiles || Main.projectile[slot].ModProjectile is not LucidRetakeStar star)
            return;

        star._caster = player;
        star._target = target;
        star._targetType = target.type;
        star.Projectile.netUpdate = true;
    }

    public override void AI()
    {
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        int index = (int)Projectile.ai[0];
        NPC target = (uint)index < Main.maxNPCs ? Main.npc[index] : null;
        if (target is not { active: true } || target.type != Projectile.ai[1] ||
            authority && (Projectile.owner != Main.myPlayer || target != _target || target.type != _targetType ||
                !LucidSnapshotPlayer.IsEquippedAuthoritative(_caster) || _caster.GetModPlayer<LucidSnapshotPlayer>().ScriptedLife ||
                !LucidSnapshotPlayer.CanStrike(_caster, target) ||
                LucidSnapshotPlayer.DamageRoot(target) != target || !target.WithinRange(_caster.Center, LucidSnapshotPlayer.RealityShutterRadius)))
        {
            if (authority)
                Projectile.Kill();
            return;
        }

        // Close the remaining distance over a fixed window, even against a moving target.
        Vector2 delta = target.Center - Projectile.Center;
        int remaining = Math.Max(1, Projectile.timeLeft - 4);
        Projectile.velocity = delta / remaining;
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (authority && (remaining == 1 || target.Hitbox.Distance(Projectile.Center) < 16f))
        {
            Player caster = _caster;
            _caster = null;
            Projectile.Kill();
            LucidSnapshotPlayer.StrikeTrueDamage(target, caster, 1_920_000, 0f, isReality: true);
        }
    }
}
