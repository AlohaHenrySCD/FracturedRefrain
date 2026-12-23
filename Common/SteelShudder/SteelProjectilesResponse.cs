using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.SteelShudder;

internal abstract class SteelOrdnance(int size) : ModProjectile
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = size;
        Projectile.hostile = true;
        Projectile.timeLeft = 110;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers) =>
        modifiers.DamageSource.SourceOtherIndex = SteelPlayer.Enforcement;

    public override bool CanHitPlayer(Player target) =>
        SteelLawSystem.Targets(target, (int)Projectile.ai[0], (int)Projectile.ai[1]);
    public override bool? CanHitNPC(NPC target) => false;
    public override bool PreDraw(ref Color lightColor) =>
        Main.LocalPlayer.GetModPlayer<HarborPlayer>() is { Region: SteelMap.Region, Room: -1 };
    public override void AI()
    {
        int owner = (int)Projectile.ai[0];
        if (Main.netMode != NetmodeID.MultiplayerClient &&
            ((uint)owner >= Main.maxPlayers || !CanHitPlayer(Main.player[owner])))
            Projectile.Kill();
        Projectile.rotation = Projectile.velocity.ToRotation();
    }
}
