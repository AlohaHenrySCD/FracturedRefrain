using FracturedRefrain.Common.Projectiles;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

internal enum Act { Hunt, Stitch, Sever, Stunned, Cage, Curtain, Shatter, Cross }
internal enum CountdownAction { Vanilla, Cancel, Intercept }
internal enum ThreadKind { Needle, Shuttle, Star, Cut, Spin, Finisher, Execution }

// One clock for attacks, weapon poses and telegraphs. Each dash has its own
// local frame 24..59 for the warning, including the return pass in the cage.
internal readonly struct TailorPattern(Act act, int tick)
{
    private int Length => act switch { Act.Cross => 336, Act.Cage => 360, _ => 300 };
    internal int Beat => tick < 0 ? -1 : tick % Length;
    internal int Cycle => tick < 0 ? 0 : tick / Length;
    internal int DashFrame => act == Act.Cross || (act == Act.Cage && Beat >= Return)
        ? Beat - Return : Beat;
    internal int VolleyFrame => act switch { Act.Cross => Beat - Return, Act.Cage => -1, _ => Beat };
    internal int FirstCut => act switch { Act.Cross => 20, Act.Cage => 230, _ => 174 };
    internal int Step => act == Act.Cage ? 14 : 18;
    internal int Count => act == Act.Hunt ? 3 : 5;
    internal const int Return = 114;
}

internal static class TailorRules
{
    internal const int Life = 30000, Contact = 62, Flight = 35, Slash = 44, Doom = 200;
    internal const int Boundary = 35;
    internal const int DashTicks = 18, DashSpeed = 56, DashRange = DashTicks * DashSpeed;
    internal const int Warning = 39, Weave = 240, Arrival = Weave - 24, Seal = 480;
    internal const int Intro = 100, Turn = 36, Dash = 60, Telegraph = Dash - 36, Lock = Dash - 14;
    internal const int SpinSweep = 18, SpinWarning = 50, Recoil = 30, KnotLife = 2300;
    internal const int CutDuration = 5, StunDuration = 150, Reattach = 126;
    internal const int HalfWidth = 800, HalfHeight = 480, Radius = 2600;

    internal const float NeedleSpeed = 19 * BossPace.Speed, StarSpeed = 5 * BossPace.Speed;
    internal const float ThrowSpeed = 21 * BossPace.Speed, RecallSpeed = 31 * BossPace.Speed;
    private const int ThrowRange = 35 * 21;
    internal static readonly int ThrowTicks = (int)System.Math.Ceiling(ThrowRange / ThrowSpeed);
    internal static readonly int RecallTick = ThrowTicks + 18 + 1;

    // Shorten the final step to keep the original far end of the tether.
    internal static float ThrowStep(int age) =>
        age < ThrowTicks ? ThrowSpeed : age == ThrowTicks ? ThrowRange - (age - 1) * ThrowSpeed : 0;

    internal static float NeedleOffset(float distance) => System.Math.Min(132f, distance * 0.4f);

    internal static CountdownAction Countdown(int ticks, bool cleared, bool moonDown, bool tailor, bool moon)
    {
        if (ticks <= 0)
            return CountdownAction.Vanilla;
        if (tailor || moon)
            return CountdownAction.Cancel;
        return cleared || moonDown ? CountdownAction.Vanilla : CountdownAction.Intercept;
    }

    internal static bool CanRematch(bool cleared, bool moonDown, bool eventActive, bool occupied) =>
        (cleared || moonDown) && !eventActive && !occupied;

    internal static int Floor(Act act, int max) =>
        act is Act.Hunt or Act.Cross or Act.Stitch or Act.Sever ? max * 3 / 10 : max / 20;

    internal static bool Locked(Act act) => act is Act.Stitch or Act.Sever or Act.Curtain or Act.Shatter;

    internal static bool CanBreak(Act act, int tick) => act == Act.Stitch && tick < Weave;

    internal static Act ResolveStitch(bool opened) => opened ? Act.Stunned : Act.Sever;

    // Even a lethal burst leaves one complete, readable attack in each new act.
    internal static Act Gate(Act act, int tick, int life, int max) =>
        act switch
        {
            Act.Hunt when life <= max * 3 / 5 => Act.Cross,
            Act.Cross when life <= Floor(act, max) && tick >= SpinWarning + CutDuration => Act.Stitch,
            Act.Cage when life <= Floor(act, max) && tick >= Dash + Warning + CutDuration => Act.Curtain,
            _ => act
        };

    internal static bool Living(bool active, bool dead, bool ghost, int life) =>
        active && !dead && !ghost && life > 0;

    internal static bool AcceptRestore(int size, int sequence, int previous) =>
        size == 5 && sequence > previous && previous >= 0;
}
