using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Puff;

public sealed class Breaker : ModProjectile
{
    public override string LocalizationCategory => "Puff.Projectiles";
    private const int Windup = 20;

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 28;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 190;
    }

    private PuffCaptain Captain
    {
        get
        {
            int index = (int)Projectile.ai[0];
            if ((uint)index >= Main.maxNPCs || !Main.npc[index].active ||
                Main.npc[index].ModNPC is not PuffCaptain captain || !captain.Playing ||
                captain.Match != Projectile.ai[1])
                return null;
            return captain;
        }
    }

    public override bool ShouldUpdatePosition() => Projectile.ai[2] > Windup;

    public override bool CanHitPlayer(Player target) =>
        Projectile.ai[2] > Windup && Captain is { } c && c.OnCourt(target);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        var wave = TextureAssets.Projectile[Type].Value;
        SpriteEffects flip = Projectile.velocity.X < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        float scale = MathHelper.Lerp(.8f, 1f, Math.Min(1, Projectile.ai[2] / Windup));
        Main.spriteBatch.Draw(wave, Projectile.Bottom - Main.screenPosition, null, Color.White,
            0, new Vector2(wave.Width / 2f, wave.Height), scale, flip, 0);
        return false;
    }

    public override void AI()
    {
        if (Captain is not { } c || MathF.Abs(Projectile.Center.X - c.Court.X) > PuffCaptain.HalfWidth)
        {
            Projectile.Kill();
            return;
        }
        if (++Projectile.ai[2] == Windup && Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.netUpdate = true;
        if (Main.netMode == NetmodeID.Server) return;
        Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.Water,
            -Projectile.velocity.X * .3f, -2);
    }
}
