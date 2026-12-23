using FracturedRefrain.Common.Hardmode.ClassAccessories;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;

namespace FracturedRefrain.Common.VanillaBalance.Weapons;

// Vanilla accumulates tags *after* ModifyHitNPC, then scales and truncates them
// together. Change that sum at its source so fractional tag multipliers still work.
public sealed class WhipTagBalance : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void Load() => IL_Projectile.Damage += ChangeTags;
    public override void Unload() => IL_Projectile.Damage -= ChangeTags;

    private static void ChangeTags(ILContext il)
    {
        ILCursor c = new(il);
        c.GotoNext(MoveType.After, i => i.MatchLdsfld(typeof(ProjectileID.Sets), nameof(ProjectileID.Sets.SummonTagDamageMultiplier)));
        c.GotoNext(MoveType.After, i => i.MatchLdsfld<NPC>(nameof(NPC.maxBuffs)), i => i.MatchBlt(out _));

        int sum = -1;
        ReplaceTag(4, 2); // Leather Whip
        ReplaceTag(6, 1); // Snapthorn
        ReplaceTag(7, 4); // Spinal Tap
        ReplaceTag(6, 6); // Cool Whip, unchanged
        int durendal = ReplaceTag(9, 4);
        int morningStar = ReplaceTag(8, 0);

        // Keep the single native roll, including when the bell is the only bonus.
        c.Index -= 5;
        c.EmitLdloc(durendal);
        c.EmitOr();
        int bell = ConductorRoll.IncludeBell(il, c);
        int crit = -1;
        c.GotoNext(i => i.MatchLdcI4(12) && i.Previous.MatchCallvirt<UnifiedRandom>(nameof(UnifiedRandom.Next)),
            i => i.MatchBge(out _), i => i.MatchLdcI4(1), i => i.MatchStloc(out crit));
        c.Remove();
        c.EmitLdloc(morningStar);
        c.EmitLdcI4(13);
        c.EmitMul();
        c.EmitLdloc(durendal);
        c.EmitLdcI4(5);
        c.EmitMul();
        c.EmitAdd();
        c.EmitLdloc(bell);
        c.EmitAdd();

        // Kaleidoscope stores its bonus in a temporary variable first.
        c.GotoNext(i => i.MatchLdcI4(20), i => i.MatchStloc(out int _), i => i.MatchLdloc(sum),
            i => i.MatchLdloc(out int _), i => i.MatchAdd(), i => i.MatchStloc(sum));
        SetConstant(c.Next, 8);

        // Abigail can reject a hit after ModifyHitNPC. Keep vanilla's tag check and
        // removal after that cap, then skip just Firecracker's explosion and bonus.
        ILLabel afterFirecracker = null;
        c.GotoNext(MoveType.After, i => i.MatchBrfalse(out afterFirecracker),
            i => i.MatchLdloc(out int _), i => i.MatchLdcI4(BuffID.FlameWhipEnemyDebuff),
            i => i.MatchCallvirt<NPC>(nameof(NPC.RequestBuffRemoval)));
        c.EmitLdcI4(1);
        c.EmitStloc(crit);
        c.EmitBr(afterFirecracker);

        int ReplaceTag(int original, int adjusted)
        {
            int active = -1;
            c.GotoNext(MoveType.After, i => i.MatchLdloc(out active), i => i.MatchBrfalse(out _),
                i => i.MatchLdloc(out sum), i => i.MatchLdcI4(original), i => i.MatchAdd(), i => i.MatchStloc(sum));
            SetConstant(c.Prev.Previous.Previous, adjusted);
            return active;
        }

        static void SetConstant(Instruction instruction, int value)
        {
            instruction.OpCode = OpCodes.Ldc_I4;
            instruction.Operand = value;
        }
    }
}
