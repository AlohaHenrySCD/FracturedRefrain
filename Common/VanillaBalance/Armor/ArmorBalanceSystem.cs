using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Armor;

// These constants are local to vanilla methods and have no dedicated tML hook.
public sealed class ArmorBalanceSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void Load()
    {
        IL_Player.UpdateManaRegen += AdjustNebulaMana;
        IL_Player.DashMovement += AdjustSolarDash;
    }

    public override void Unload()
    {
        IL_Player.DashMovement -= AdjustSolarDash;
        IL_Player.UpdateManaRegen -= AdjustNebulaMana;
    }

    private void AdjustNebulaMana(ILContext il)
    {
        ILCursor c = new(il);
        if (!c.TryGotoNext(i => i.MatchLdcI4(6), i => i.MatchStloc(out int _),
                i => i.MatchLdarg(0), i => i.MatchLdarg(0),
                i => i.MatchLdfld<Player>(nameof(Player.nebulaManaCounter))))
        {
            Mod.Logger.Warn("Could not locate Nebula mana counter. Keeping vanilla regeneration.");
            return;
        }

        // 60 ticks × one stack / 12 = 5 mana per second.
        c.Next.OpCode = OpCodes.Ldc_I4;
        c.Next.Operand = 12;
    }

    private void AdjustSolarDash(ILContext il)
    {
        // Shield of Cthulhu also calls GiveImmuneTimeForCollisionAttack(4) earlier.
        ILCursor c = new(il);
        if (c.TryGotoNext(MoveType.After, i => i.MatchCall<Player>(nameof(Player.ConsumeSolarFlare))) &&
            c.TryGotoNext(i => i.MatchLdcR4(150f), i => i.MatchCall<StatModifier>(nameof(StatModifier.ApplyTo))))
        {
            Instruction damage = c.Next;
            if (c.TryGotoNext(i => i.MatchLdcI4(4), i => i.MatchCall<Player>("GiveImmuneTimeForCollisionAttack")))
            {
                damage.Operand = 400f;
                c.Next.OpCode = OpCodes.Ldc_I4;
                c.Next.Operand = 12;
                return;
            }
        }
        Mod.Logger.Warn("Could not locate Solar Flare dash. Keeping vanilla damage and immunity.");
    }
}
