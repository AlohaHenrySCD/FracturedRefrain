using System;

namespace FracturedRefrain.Common.Systems;

internal static class RehearsalRules
{
    internal const int Duration = 60 * 60;
    internal const int Confetti = 10 * 60;
    internal const int StepLifetime = 4 * 60;
    internal const float Gravity = 0.125f;
    internal static int Balls(int tick) => tick >= Duration ? 0 : 1 + tick / (20 * 60);

    // AI adds gravity before Terraria integrates position.
    internal static float VerticalSpeed(float deltaY, int ticks) =>
        deltaY / ticks - Gravity * (ticks + 1) / 2;

    internal static bool Crosses(float previous, float current, float top, float dx) =>
        previous <= top && current >= top && current - previous is > 0f and <= 32f && Math.Abs(dx) <= 26f;

    internal static float JumpSpeed(float gravity) =>
        -MathF.Sqrt(2f * 112f * Math.Clamp(gravity, 0.05f, 1f));
}

internal sealed class RehearsalRewards
{
    private int catches;
    private bool bell, knot;

    // A missing drop slot retries on the next catch. Already owned counts as claimed.
    internal void Catch(Func<bool, bool> giveMissing)
    {
        catches++;
        if (!bell)
            bell = giveMissing(false);
        if (!knot && catches >= 15)
            knot = giveMissing(true);
    }
}

internal struct BounceRecovery
{
    // Count down only after touching actual terrain. Zero velocity at the apex is not a landing.
    private int ticks;
    internal bool Ready => ticks == 0;
    internal bool WaitingForGround => ticks < 0;
    internal void Spend() => ticks = -1;

    internal void Update(bool grounded)
    {
        if (WaitingForGround && grounded)
            ticks = 270;
        else if (ticks > 0)
            ticks--;
    }
}
