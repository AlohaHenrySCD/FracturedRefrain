using System;
using FracturedRefrain.Common.Projectiles;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

// Follow a fixed path after the warning. Keep both ends of the original damage
// window (steps 0..Steps-1) and the ten harmless fade frames.
internal readonly record struct NotebookFlight(int Windup, int Steps)
{
    private int LastStep => (int)MathF.Ceiling((Steps - 1) / BossPace.Speed);
    internal int Lifetime => Windup + LastStep + 1 + 10;
    internal float Travel(float age)
    {
        float elapsed = age - Windup;
        if (elapsed > LastStep)
            return Steps - 1 + (elapsed - LastStep) * BossPace.Speed;
        return Math.Clamp(elapsed * BossPace.Speed, 0, Steps - 1);
    }
}
