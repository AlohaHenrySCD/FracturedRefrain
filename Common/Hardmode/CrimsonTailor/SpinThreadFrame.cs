using System;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

// A view of the current projectile tick, including for late joins. No separate animation clock.
internal readonly struct SpinThreadFrame
{
    internal readonly int Age;
    private readonly bool grazed;

    internal SpinThreadFrame(int age, bool grazed)
    {
        Age = age;
        this.grazed = grazed;
    }

    // AI applies its final rotation on tick 18, so that draw already has the locked angle.
    internal bool Turning => Age < TailorRules.SpinSweep;
    internal int CutAge => Age - TailorRules.SpinWarning;
    internal bool Cutting => CutAge is >= 0 and < 5;
    internal float Tension => Math.Clamp((CutAge + 8) / 7f, 0, 1);
    internal float Recoil => Math.Clamp((CutAge - 4) / 6f, 0, 1);
    internal float SilverFlash => grazed && CutAge >= -7 ? Math.Clamp(1 - CutAge / 5f, 0, 1) : 0;
}
