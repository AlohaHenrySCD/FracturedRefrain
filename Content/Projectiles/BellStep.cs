using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class BellStep : ModProjectile
{
    internal bool Live => Projectile.active && Projectile.ModProjectile == this;

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 16;
        Projectile.aiStyle = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.netImportant = true;
        Projectile.timeLeft = RehearsalRules.StepLifetime;
    }

    public override bool? CanDamage() => false;
    public override bool? CanCutTiles() => false;

    internal static bool Solid(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        // Platforms set both flags and use frame Y for style. Only top-only furniture needs row zero.
        return tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] ||
            Main.tileSolidTop[tile.TileType] && tile.TileFrameY == 0);
    }

    internal static bool Valid(int x, int y) => WorldGen.InWorld(x, y, 4) &&
        !Collision.SolidCollision(new Vector2(x * 16 - 10, y * 16), 36, 16) &&
        (Solid(x, y + 1) || Solid(x, y + 2) ||
            Solid(x, y + 3) && !Main.tile[x, y + 3].IsHalfBlock && !Main.tile[x, y + 3].TopSlope);

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            int caster = (int)Projectile.ai[0];
            Point tile = Projectile.Center.ToTileCoordinates();
            if (Projectile.owner != Main.myPlayer || (uint)caster >= Main.maxPlayers || !Valid(tile.X, tile.Y))
            {
                Projectile.Kill();
                return;
            }
            Main.player[caster].GetModPlayer<BounceBellPlayer>().TryStep(this);
        }
        if (Main.netMode != NetmodeID.Server && Projectile.localAI[0]++ == 0)
            SoundEngine.PlaySound(SoundID.Item35, Projectile.Center);
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.Server || timeLeft <= 0)
            return;
        SoundEngine.PlaySound(SoundID.Item37, Projectile.Center);
        for (int i = 0; i < 10; i++)
            Dust.NewDustDirect(Projectile.position, Projectile.width, 8, DustID.Confetti_Yellow, 0, -2f);
    }

    private float Fade => MathHelper.Clamp(Projectile.timeLeft / 30f, 0f, 1f);

    public override void PostDraw(Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || !ModVfxAssets.TryGet(ModVfxAssets.StarFlare4Pt, out Texture2D star))
            return;

        // The glints meet at the pad's centre once per second, then twice in its last second.
        int period = Projectile.timeLeft > 60 ? 60 : 30;
        float t = (Projectile.timeLeft - 1) % period / (float)period;
        Vector2 top = Projectile.Center - Main.screenPosition - new Vector2(0, 5);
        Color tint = period == 60 ? new Color(147, 255, 248, 0) : new Color(255, 189, 94, 0);
        float strength = (1 - t * t) * Fade;
        for (int side = -1; side <= 1; side += 2)
            Main.EntitySpriteDraw(star, top + new Vector2(side * t * 16f, 0), null,
                tint * strength, 0f, star.Size() / 2, 20f / star.Width, SpriteEffects.None);
    }

    public override Color? GetAlpha(Color lightColor) =>
        Color.Lerp(lightColor, Color.White, 0.65f) * Fade;
}
