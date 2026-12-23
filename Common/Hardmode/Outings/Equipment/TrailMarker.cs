using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

public abstract class TrailMarker : ModProjectile
{
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Outings/Equipment/{Name}";
    public override string LocalizationCategory => "TrailTools.Projectiles";
    protected Player Owner => Main.player[Projectile.owner];

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.netImportant = true;
        Projectile.timeLeft = 360;
    }

    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;

    public override bool PreAI()
    {
        if ((uint)Projectile.owner < Main.maxPlayers && Owner.active && !Owner.dead && !Owner.ghost &&
            Projectile.Center.X > 0 && Projectile.Center.X < Main.maxTilesX * 16 &&
            Projectile.Center.Y > 0 && Projectile.Center.Y < Main.maxTilesY * 16) return true;
        Projectile.Kill();
        return false;
    }

    protected bool Visible => Main.netMode != NetmodeID.Server && (uint)Projectile.owner < Main.maxPlayers &&
        Owner.active && TrailTool.Allied(Owner, Main.LocalPlayer);

    protected void Arrow(Vector2 position, float angle, Color color, float scale)
    {
        Texture2D texture = TextureAssets.Projectile[ModContent.ProjectileType<TrailGuide>()].Value;
        Main.EntitySpriteDraw(texture, position - Main.screenPosition, null, color,
            angle, texture.Size() * .5f, scale, SpriteEffects.None);
    }
}

public sealed class TrailGuide : TrailMarker
{
    // ai[0] = -1 (floor), 0 (open drop), positive (return lease in ticks).
    // ai[1..2] = second goal in world pixels for a return guide.
    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;

    private static Projectile Find(Player player, bool route)
    {
        foreach (Projectile marker in Main.ActiveProjectiles)
            if (marker.owner == player.whoAmI && marker.type == ModContent.ProjectileType<TrailGuide>() &&
                (marker.ai[0] > 0) == route)
                return marker;
        return null;
    }

    internal static void Survey(Player player, Vector2 room, bool floor)
    {
        Find(player, false)?.Kill();
        Projectile.NewProjectile(player.GetSource_ItemUse(player.HeldItem), room, Vector2.Zero,
            ModContent.ProjectileType<TrailGuide>(), 0, 0, player.whoAmI, floor ? -1 : 0);
    }

    internal static void Stop(Player player) => Find(player, true)?.Kill();

    internal static void Return(Player player, Vector2 turn, Vector2 beyond)
    {
        Projectile marker = Find(player, true);
        if (marker == null)
        {
            Projectile.NewProjectile(player.GetSource_Misc("TrailRoute"), turn, Vector2.Zero,
                ModContent.ProjectileType<TrailGuide>(), 0, 0, player.whoAmI, 240, beyond.X, beyond.Y);
            return;
        }
        if (marker.Center == turn && marker.ai[1] == beyond.X && marker.ai[2] == beyond.Y &&
            marker.ai[0] > 120) return;
        marker.Center = turn;
        marker.ai[0] = 240;
        marker.ai[1] = beyond.X;
        marker.ai[2] = beyond.Y;
        marker.netUpdate = true;
    }

    public override void AI()
    {
        if (Projectile.ai[0] > 0)
        {
            Projectile.timeLeft = 360;
            if (--Projectile.ai[0] <= 0) Projectile.Kill();
        }
        else if (Visible)
            Lighting.AddLight(Projectile.Center, Projectile.ai[0] < 0
                ? new Vector3(.25f, .85f, .75f) : new Vector3(.95f, .58f, .2f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!Visible) return false;
        if (Projectile.ai[0] > 0)
        {
            Trace(Owner.Center, Projectile.Center, Color.LightSkyBlue);
            Trace(Projectile.Center, new Vector2(Projectile.ai[1], Projectile.ai[2]), Color.CornflowerBlue);
        }
        else Trace(Owner.Center, Projectile.Center, Projectile.ai[0] < 0 ? Color.Aquamarine : Color.Orange);
        return false;
    }

    private void Trace(Vector2 start, Vector2 end, Color color)
    {
        Vector2 leg = end - start;
        float distance = leg.Length();
        if (!float.IsFinite(distance) || distance <= 2) return;
        float angle = leg.ToRotation();
        Vector2 step = leg / distance * 56;
        for (int i = 1; i <= 16 && i * 56 < distance - 20; i++)
            Arrow(start + step * i, angle, color * .84f, .64f);
        Arrow(end, angle, color, .93f);
    }
}

public sealed class TrailSign : TrailMarker
{
    // The owner observes crossings. Only the resulting octant travels in ai[0].
    private bool[] nearby;

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.timeLeft = 10 * 60 * 60;
    }

    internal static void PlaceOrFlip(Player player)
    {
        Vector2 point = Main.MouseWorld.ToTileCoordinates().ToWorldCoordinates();
        if (!player.WithinRange(point, 96) || !WorldGen.InWorld((int)point.X / 16, (int)point.Y / 16, 3) ||
            Collision.SolidCollision(point - new Vector2(8), 16, 16) ||
            !Collision.CanHitLine(player.Center, 1, 1, point, 1, 1))
        {
            TrailTool.Tell(player, "Blocked");
            return;
        }
        foreach (Projectile sign in Main.ActiveProjectiles)
        {
            if (sign.owner != player.whoAmI || sign.type != ModContent.ProjectileType<TrailSign>()) continue;
            if (sign.WithinRange(point, 24))
            {
                sign.ai[0] = (sign.ai[0] + 4) % 8;
                sign.netUpdate = true;
                return;
            }
            sign.Kill();
        }
        Projectile.NewProjectile(player.GetSource_ItemUse(player.HeldItem), point, Vector2.Zero,
            ModContent.ProjectileType<TrailSign>(), 0, 0, player.whoAmI, player.direction == 1 ? 0 : 4);
    }

    public override void AI()
    {
        if (Main.netMode == NetmodeID.Server || Projectile.owner != Main.myPlayer) return;
        nearby ??= new bool[Main.maxPlayers];
        for (int i = 0; i < nearby.Length; i++)
        {
            Player player = Main.player[i];
            if (!player.active || player.dead || player.ghost || !TrailTool.Allied(Owner, player) ||
                !Projectile.WithinRange(player.Center, 128))
            {
                nearby[i] = false;
                continue;
            }
            if (!nearby[i])
                nearby[i] = Projectile.WithinRange(player.Center, 32) &&
                    Collision.CanHitLine(Projectile.Center, 1, 1, player.Center, 1, 1);
            else if (!Projectile.WithinRange(player.Center, 48))
            {
                nearby[i] = false;
                float angle = (player.Center - Projectile.Center).ToRotation();
                int octant = ((int)MathF.Round(angle / MathHelper.PiOver4) + 8) % 8;
                if (Projectile.ai[0] == octant) continue;
                Projectile.ai[0] = octant;
                Projectile.netUpdate = true;
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!Visible) return false;
        Texture2D board = TextureAssets.Projectile[Type].Value;
        Main.EntitySpriteDraw(board, Projectile.Center - Main.screenPosition, null, Color.White,
            0, board.Size() * .5f, 1f, SpriteEffects.None);
        Arrow(Projectile.Center - new Vector2(0, 28), Projectile.ai[0] * MathHelper.PiOver4, Color.Gold, 1);
        return false;
    }
}
