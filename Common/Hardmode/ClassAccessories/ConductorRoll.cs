using System;
using FracturedRefrain.Common.VanillaBalance;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace FracturedRefrain.Common.Hardmode.ClassAccessories;

// WhipTagBalance owns this hook normally. When Calamity owns the vanilla rebalance
// we can still extend the stock tag roll without changing any of its tag values.
public sealed class ConductorRoll : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => !VanillaBalanceSystem.Enabled;
    public override void Load() => IL_Projectile.Damage += ExtendNativeRoll;
    public override void Unload() => IL_Projectile.Damage -= ExtendNativeRoll;

    private void ExtendNativeRoll(ILContext il)
    {
        ILCursor c = new(il);
        int morningStar = -1;
        if (!c.TryGotoNext(i => i.MatchLdsfld(typeof(ProjectileID.Sets), nameof(ProjectileID.Sets.SummonTagDamageMultiplier))) ||
            !c.TryGotoNext(i => i.MatchLdloc(out int _), i => i.MatchLdfld<NPC>(nameof(NPC.buffTime))) ||
            !c.TryGotoNext(i => i.MatchLdloc(out morningStar), i => i.MatchBrfalse(out _),
                i => i.MatchLdloc(out int _), i => i.MatchLdcI4(8), i => i.MatchAdd(), i => i.MatchStloc(out int _),
                i => i.MatchCall<Main>("get_rand"), i => i.MatchLdcI4(100),
                i => i.MatchCallvirt<UnifiedRandom>(nameof(UnifiedRandom.Next)), i => i.MatchLdcI4(12),
                i => i.MatchBge(out _)))
        {
            Mod.Logger.Warn("Conductor bells could not extend the third-party summon tag roll.");
            return;
        }
        c.Index++;
        int bell = IncludeBell(il, c);
        // Bell-only hits now enter the same branch. Retain the vanilla flat
        // damage and crit chance only for an actual Morning Star tag.
        c.GotoNext(MoveType.After, i => i.MatchLdcI4(8));
        c.EmitLdloc(morningStar);
        c.EmitMul();
        c.GotoNext(MoveType.After, i => i.MatchLdcI4(12));
        c.EmitLdloc(morningStar);
        c.EmitMul();
        c.EmitLdloc(bell);
        c.EmitAdd();
    }

    // Stack on entry: any tag active? Let concert-only hits take this branch
    // too. The existing comparison reuses the same chance from this local.
    internal static int IncludeBell(ILContext il, ILCursor c)
    {
        int target = -1;
        ILCursor scan = new(il);
        scan.GotoNext(i => i.MatchLdsfld(typeof(ProjectileID.Sets), nameof(ProjectileID.Sets.SummonTagDamageMultiplier)));
        scan.GotoNext(i => i.MatchLdloc(out target), i => i.MatchLdfld<NPC>(nameof(NPC.buffTime)));
        int index = il.Body.Variables.Count;
        il.Body.Variables.Add(new VariableDefinition(il.Import(typeof(int))));
        c.EmitLdarg(0);
        c.EmitLdloc(target);
        c.EmitDelegate<Func<Projectile, NPC, int>>(ConductorPlayer.CritBonus);
        c.EmitDup();
        c.EmitStloc(index);
        c.EmitOr();
        return index;
    }
}
