using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Harbor;

// 星汐按海平面和地形占据空间。原版液体、wet 标志和微光转化都不参与。
internal static class StarTide
{
    internal const int Surface = HarborMap.Sea * 16;

    internal static bool Submerged(Vector2 worldPosition)
    {
        if (worldPosition.Y < Surface || !HarborMap.InTide(worldPosition))
            return false;

        int x = (int)worldPosition.X, y = (int)worldPosition.Y;
        if (!WorldGen.InWorld(x / 16, y / 16))
            return false;
        Tile tile = Main.tile[x / 16, y / 16];
        if (!WorldGen.SolidOrSlopedTile(tile))
            return true;

        // 半砖、斜坡只占各自的实心部分。
        x %= 16;
        y %= 16;
        return tile.Slope switch
        {
            SlopeType.SlopeDownLeft => y < x,
            SlopeType.SlopeDownRight => y < 15 - x,
            SlopeType.SlopeUpLeft => y > 15 - x,
            SlopeType.SlopeUpRight => y > x,
            _ => tile.IsHalfBlock && y < 8
        };
    }
}

public sealed class StarTidePlayer : ModPlayer
{
    public override void PreUpdateMovement()
    {
        if (!HarborMap.Active || Player.dead || Player.ghost || Player.mount.Cart || Player.pulley
            || Player.grappling[0] >= 0 || Player.tongued || Player.frozen || Player.stoned || Player.webbed)
            return;

        HarborPlayer harbor = Player.GetModPlayer<HarborPlayer>();
        if (harbor.Room >= 0 || harbor.Sailing || !StarTide.Submerged(Player.Bottom - Vector2.UnitY * 2))
            return;

        // 原版已施加重力。以半身吃水为平衡点，深处松开方向键会缓慢浮回水面。
        float depth = Player.Bottom.Y - StarTide.Surface;
        float rise = Math.Clamp((Player.height * 0.54f - depth) * 0.16f, -2.2f, 1.6f);
        float target = Player.controlDown ? 4.8f : Player.controlUp || Player.controlJump ? -6f : rise;
        float speed = Player.velocity.Y - Player.gravity * Player.gravDir;
        Player.velocity.Y = MathHelper.Lerp(Math.Clamp(speed, -7f, 7f), target, 0.18f);
        Player.velocity.X *= Player.controlLeft || Player.controlRight ? 0.98f : 0.92f;
        Player.fallStart = (int)(Player.position.Y / 16);

        if (Main.netMode == NetmodeID.Server || !StarTideSystem.Outdoors)
            return;
        Lighting.AddLight(Player.Center, 0.29f, 0.57f, 0.85f);
        if (Math.Abs(Player.velocity.X) + Math.Abs(Player.velocity.Y) < 1f || Main.GameUpdateCount % 5 != 0)
            return;

        Vector2 at = Player.Bottom - new Vector2(Player.velocity.X * 1.5f, 3f);
        Dust foam = Dust.NewDustPerfect(at, DustID.PortalBoltTrail, -Player.velocity * 0.13f - Vector2.UnitY,
            80, new Color(116, 225, 255), 0.85f);
        foam.noGravity = true;
    }
}
