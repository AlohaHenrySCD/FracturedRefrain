using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class BounceBellPlayer : ModPlayer
{
    private BellStep step;
    private BounceRecovery recovery;
    private Vector2 previous, feet;
    private uint? lastUse;
    private bool grappledDuringMovement;
    private bool cushion;

    // Fall damage is resolved at the beginning of the update AFTER terrain contact.
    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) =>
        cushion && damageSource.SourceOtherIndex == 0;

    public override void UpdateDead()
    {
        cushion = false;
        recovery.Update(true);
    }

    internal void Place(int x, int y)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Player.active || Player.dead || Player.ghost ||
            Player.noItems || Player.CCed || Player.HeldItem.type != ModContent.ItemType<BounceBell>() ||
            Player.HeldItem.stack != 1 || lastUse is uint last && unchecked(Main.GameUpdateCount - last) < 20 ||
            !WorldGen.InWorld(x, y, 5) || !Player.WithinRange(new(x * 16 + 8, y * 16 + 8), 320f))
            return;
        lastUse = Main.GameUpdateCount;
        if (step?.Live == true)
            return;

        if (BellStep.Solid(x, y))
            y--;
        if (!BellStep.Valid(x, y))
            return;

        int index = Projectile.NewProjectile(Player.GetSource_ItemUse(Player.HeldItem),
            new Vector2(x * 16 + 8, y * 16 + 8), Vector2.Zero, ModContent.ProjectileType<BellStep>(),
            0, 0, Main.myPlayer, Player.whoAmI);
        if (index < Main.maxProjectiles)
            step = Main.projectile[index].ModProjectile as BellStep;
    }

    public override void PlayerDisconnect()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && step?.Live == true)
            step.Projectile.Kill();
        step = null;
        previous = feet = default;
        cushion = false;
        recovery = default;
        lastUse = null;
        grappledDuringMovement = false;
    }

    // Player.Update clears grappling before PostUpdate. Hook AI later rebuilds it in slot order.
    public override void PreUpdateMovement() => grappledDuringMovement = Player.grappling[0] >= 0;

    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI != Main.myPlayer)
            return;
        if (!recovery.WaitingForGround || !OnFoot)
            cushion = false;
        previous = feet;
        feet = Player.Bottom;
        recovery.Update(recovery.WaitingForGround && OnFoot && Player.velocity.Y == 0 && HasSupport());
    }

    private bool HasSupport()
    {
        // Check exact foot contact. A probe below the feet can reach a floor while hovering.
        int y = (int)feet.Y / 16;
        float right = Player.position.X + Player.width;
        for (int x = (int)Player.position.X / 16; x * 16f < right; x++)
        {
            if (!WorldGen.InWorld(x, y, 1))
                return false;
            Tile tile = Main.tile[x, y];
            if (!BellStep.Solid(x, y) || (Main.tileSolidTop[tile.TileType] && (Player.controlDown || Player.stairFall)))
                continue;
            // Match SlopeCollision at the uphill edge of the player's feet.
            float offset = tile.Slope switch
            {
                SlopeType.SlopeDownLeft => Player.position.X - x * 16f,
                SlopeType.SlopeDownRight => (x + 1) * 16f - right,
                _ => tile.IsHalfBlock ? 8f : 0f
            };
            if (feet.Y == y * 16f + MathHelper.Max(0f, offset))
                return true;
        }
        return false;
    }

    private bool OnFoot => !grappledDuringMovement && Player.grappling[0] < 0 &&
        Player.gravDir == 1f && !Player.mount.Active;

    internal void TryStep(BellStep pad)
    {
        if (pad != step || !Player.active || Player.dead || Player.ghost)
        {
            pad.Projectile.Kill();
            return;
        }
        foreach (Player user in Main.ActivePlayers)
        {
            if (user.dead || user.ghost || (user != Player && user.InOpposingTeam(Player)) ||
                Main.netMode == NetmodeID.Server && Netplay.Clients[user.whoAmI].State != 10)
                continue;
            BounceBellPlayer rider = user.GetModPlayer<BounceBellPlayer>();
            Vector2 top = pad.Projectile.Top;
            if (!rider.OnFoot || !rider.recovery.Ready || !RehearsalRules.Crosses(rider.previous.Y, rider.feet.Y, top.Y,
                rider.feet.X - top.X) || Vector2.DistanceSquared(rider.previous, rider.feet) > 40f * 40f)
                continue;

            // Consume before launching. A second pad checks the rider's lock in this same tick.
            pad.Projectile.Kill();
            Launch(user);
            RehearsalPackets.Bounce(user);
            break;
        }
    }

    internal static void Launch(Player player)
    {
        // A player can mount or grapple while the server's reply is in flight.
        BounceBellPlayer rider = player.GetModPlayer<BounceBellPlayer>();
        if (!rider.OnFoot)
            return;
        rider.recovery.Spend();
        rider.cushion = true;
        player.velocity.Y = RehearsalRules.JumpSpeed(player.gravity);
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
    }
}
