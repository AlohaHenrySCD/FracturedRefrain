using FracturedRefrain.Common.Projectiles;

namespace FracturedRefrain.Common.Systems;

// World byte only. The choice and reflection packets still use the original 0..2 values.
public enum AzureLoongFate : byte { None = 0, Slain = 1, Spared = 2, Pending = 3 }

internal static class AzureLoongRules
{
    internal const int GroundDamage = 18, OrbDamage = 16, SweepDamage = 21, StrikeDamage = 21;
    internal const float Pursuit = 1.15f;
    internal const int GlideWindup = 24;
    internal static int GlideTicks(bool vertical, bool charged) =>
        GlideWindup + (vertical ? (charged ? 157 : 219) : (charged ? 151 : 214));

    internal static float GroundWaveSpeed(bool charged) => (charged ? 10 : 7) * BossPace.Speed;

    internal static bool ChargedSegment(int waveTick, int index)
    {
        if (waveTick < 20 || index < 2) return false;
        int front = 2 + (int)((waveTick - 20) * BossPace.Speed / 2);
        return index <= front && index > front - 6;
    }

    internal static bool CanFight(AzureLoongFate fate, bool spar, bool mainWorld, bool evilDown, bool hardMode) =>
        mainWorld && evilDown && !hardMode &&
        (spar ? fate == AzureLoongFate.Spared : fate is AzureLoongFate.None or AzureLoongFate.Slain);

    internal static bool CanRecall(AzureLoongFate fate, bool mainWorld, bool evilDown) =>
        mainWorld && evilDown && fate == AzureLoongFate.Pending;

    internal static bool CanChoose(AzureLoongFate fate, AzureLoongFate choice) =>
        fate == AzureLoongFate.Pending && choice is AzureLoongFate.Slain or AzureLoongFate.Spared;

    internal static bool CanRecord06(AzureLoongFate fate, bool redemption, bool moonLordDown) =>
        redemption ? fate == AzureLoongFate.Slain && moonLordDown : fate == AzureLoongFate.Spared;

    internal static bool ValidSlot(float slot, int max) =>
        (uint)(int)slot < max && slot == (int)slot;
}
