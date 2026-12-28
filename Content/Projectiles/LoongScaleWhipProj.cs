using System.Collections.Generic;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class LoongScaleWhipProj : ModProjectile
{
    private bool splashed;

    public override void SetStaticDefaults() => ProjectileID.Sets.IsAWhip[Type] = true;

    public override void SetDefaults() => Projectile.DefaultToWhip();

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(ModContent.BuffType<LoongWhipTagBuff>(), 240);
        Main.player[Projectile.owner].MinionAttackTargetNPC = target.whoAmI;
        if (!splashed && Main.netMode != NetmodeID.Server && Projectile.owner == Main.myPlayer)
        {
            splashed = true;
            LoongArc.Splash(Projectile, target);
        }
        Projectile.damage = (int)(Projectile.damage * 0.75f);
    }

    public override void PostAI()
    {
        if (Main.netMode == NetmodeID.Server || Projectile.numUpdates != 0)
            return;

        var points = new List<Vector2>();
        Projectile.FillWhipControlPoints(Projectile, points);
        Dust.NewDustPerfect(points[^1], DustID.Electric, Vector2.Zero, Scale: 0.7f).noGravity = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var points = new List<Vector2>();
        Projectile.FillWhipControlPoints(Projectile, points);
        var texture = TextureAssets.Projectile[Type].Value;
        for (int i = 1; i < points.Count; i++)
        {
            Vector2 diff = points[i] - points[i - 1];
            var scale = new Vector2(i == points.Count - 1 ? 1.3f : 0.85f, (diff.Length() + 2) / texture.Height);
            Main.EntitySpriteDraw(texture, points[i - 1] - Main.screenPosition, null, Color.White,
                diff.ToRotation() - MathHelper.PiOver2, new Vector2(texture.Width / 2, 0), scale, SpriteEffects.None);
        }
        return false;
    }
}
