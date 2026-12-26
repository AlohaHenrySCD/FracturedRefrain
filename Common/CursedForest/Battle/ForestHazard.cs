using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// Position is a fixed anchor; ai[2] is a signed timeline. The same clock and geometry
// drive drawing and collision, including on a client joining halfway through a cast.
public abstract class ForestHazard : ModProjectile
{
    protected int Age => (int)Projectile.ai[2];
    protected abstract int Finish { get; }
    protected virtual bool Dangerous => Age >= 0;
    protected bool Attached => HangingMan.Holds((int)Projectile.ai[0], Projectile.ai[1]);
    protected virtual int Margin => 1800;
    protected static float Ease(float t) => MathHelper.SmoothStep(0, 1, Math.Clamp(t, 0, 1));

    public override string Texture => HangingMan.Art + Name;
    public override string LocalizationCategory => "ForestBattle.Projectiles";
    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = Margin;
        ProjectileID.Sets.DontAttachHideToAlpha[Type] = true;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 10;
        Projectile.aiStyle = -1;
        Projectile.hide = this is not ForestEye;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 360;
    }

    public sealed override void DrawBehind(int index, List<int> behindNPCsAndTiles, List<int> behindNPCs,
        List<int> behindProjectiles, List<int> overPlayers, List<int> overWiresUI)
    {
        // Keep the puppet visible where the leaves converge and the eye above the roots.
        if (Projectile.hide)
            behindNPCs.Add(index);
    }

    public sealed override bool ShouldUpdatePosition() => false;
    public sealed override bool? CanCutTiles() => false;
    public sealed override bool? CanDamage() => Attached && Dangerous && Age < Finish ? null : false;

    public sealed override void AI()
    {
        Projectile.ai[2]++;
        if (Age >= Finish || (!Attached && Main.netMode != NetmodeID.MultiplayerClient))
        {
            Projectile.Kill();
            return;
        }
        if (!Attached)
            return;
        UpdateAttack();
        if (Main.netMode != NetmodeID.Server && Projectile.active)
            Effects();
    }

    protected virtual void UpdateAttack() { }
    protected virtual void Effects() { }

    protected static bool Hits(Rectangle target, Vector2 from, Vector2 to, float width)
    {
        // A short leaf step can be completely inside the hitbox without crossing an edge.
        if (target.Contains(from.ToPoint()) || target.Contains(to.ToPoint()))
            return true;
        float at = 0;
        return Collision.CheckAABBvLineCollision(target.TopLeft(), target.Size(), from, to, width, ref at);
    }

    public sealed override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode != NetmodeID.Server && Attached && Age < Finish)
            Draw(Main.spriteBatch, TextureAssets.Projectile[Type].Value, Projectile.Center - Main.screenPosition);
        return false;
    }

    protected abstract void Draw(SpriteBatch batch, Texture2D texture, Vector2 center);
}
