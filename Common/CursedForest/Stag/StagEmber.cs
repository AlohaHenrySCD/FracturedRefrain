using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed class StagEmber : ModProjectile
{
    internal const int Drop = 0, Wave = 1;
    private int Age => (int)Projectile.ai[2];
    private bool Skimming => Projectile.ai[1] == Wave;
    private bool Attached => ForestStory.Exploring && (uint)Projectile.ai[0] < Main.maxNPCs &&
        Main.npc[(int)Projectile.ai[0]] is { active: true, ModNPC: ForestStag };
    public override string Texture => ForestStag.Art + Name;
    public override string LocalizationCategory => "ForestStag.Projectiles";
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;

    public override void SetDefaults()
    {
        Projectile.aiStyle = -1;
        Projectile.width = Projectile.height = 20;
        Projectile.timeLeft = 188;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
    }

    public override bool ShouldUpdatePosition() => Age >= 0;
    public override bool? CanCutTiles() => false;
    public override bool? CanDamage() => Age >= 0 && Attached ? null : false;
    public override bool CanHitPlayer(Player target) => target.Center.X >= 895 * 16 && target.Center.X < 1010 * 16;

    public override void AI()
    {
        Projectile.ai[2]++;
        Vector2 p = Projectile.Center;
        if (Age > (Skimming ? 139 : 53) || p.Y > 458 * 16 ||
            Age > 0 && (p.X < 894 * 16 || p.X > 1011 * 16) ||
            !Attached && Main.netMode != NetmodeID.MultiplayerClient)
        {
            Projectile.Kill();
            return;
        }

        if (Main.netMode == NetmodeID.Server)
            return;
        Lighting.AddLight(p, .76f, .19f, .23f);
        if (Age == 0)
            SoundEngine.PlaySound(SoundID.Item20 with { Volume = .35f, Pitch = Skimming ? -.7f : .16f }, p);
        if (Age > 0 && Age % 2 == 0)
            ForestGuide.Spark(p, Projectile.velocity * -.15f, new Color(255, 90, 105));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || !Attached)
            return false;
        SpriteBatch batch = Main.spriteBatch;
        Vector2 p = Projectile.Center - Main.screenPosition;
        if (Age < 0)
        {
            float f = Math.Clamp(1 + Age / 40f, 0, 1);
            Vector2 tip = p + Projectile.velocity * (Skimming ? 133 : 53);
            ForestInk.Line(batch, p, tip, 16, new Color(246, 49, 65) * (.085f + .13f * f));
            ForestInk.Guide(batch, p, tip, new Color(255, 117, 145), f);
        }
        var tex = TextureAssets.Projectile[Type].Value;
        var frame = new Rectangle(0, Skimming ? 44 : 0, 52, 44);
        batch.Draw(tex, p, frame, Color.White, Projectile.velocity.ToRotation(), new Vector2(33, 22),
            Age < 0 ? .75f : 1, SpriteEffects.None, 0);
        return false;
    }
}
