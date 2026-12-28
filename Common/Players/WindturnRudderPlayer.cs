using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class WindturnRudderPlayer : ModPlayer
{
    internal bool Equipped;

    public override void ResetEffects() => Equipped = false;

    // Apply after wing and extra jump modifiers, immediately before HorizontalMovement.
    public override void PostUpdateRunSpeeds()
    {
        if (!Equipped || Player.mount.Active || Player.pulley || Player.grappling[0] >= 0)
            return;

        float fallSpeed = Player.velocity.Y * Player.gravDir;
        if (fallSpeed == 0f)
            return;

        Player.runAcceleration *= 1.35f;
        if (fallSpeed > 0f)
        {
            Player.runSlowdown *= 1.45f;
            if (Player.controlDown && !Player.controlJump && fallSpeed < Player.maxFallSpeed)
                Player.velocity.Y += Player.gravDir * System.MathF.Min(.18f, Player.maxFallSpeed - fallSpeed);
        }
        else if (Player.controlJump && Player.wingsLogic > 0 && fallSpeed > -6f &&
                 SkyMotion.Flying(Player.wingTime, Player.wingTimeMax, Player.empressBrooch, Player.jump))
            Player.velocity.Y -= Player.gravDir * System.MathF.Min(.10f, 6f + fallSpeed);
    }
}
