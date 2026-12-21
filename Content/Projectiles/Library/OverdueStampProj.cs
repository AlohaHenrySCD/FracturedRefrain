using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.Library;

public sealed class OverdueStampProj : ModProjectile
{
    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 24;
        Projectile.hostile = Projectile.npcProj = true;
        Projectile.timeLeft = 180;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Projectile.Center, 0.5f, 0.04f, 0.04f);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(ModContent.BuffType<OverdueSlowBuff>(), 150);
        if (Main.netMode != NetmodeID.Server)
            CombatText.NewText(target.Hitbox, Color.Crimson, Language.GetTextValue(GrandLibraryWorldSystem.TextKey + "Overdue"));
    }
}
