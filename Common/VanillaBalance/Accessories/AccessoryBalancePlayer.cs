using System;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.VanillaBalance.Accessories;

public sealed class AccessoryBalancePlayer : ModPlayer
{
    internal bool Insignia, Balloon, SniperScope, Ninja;
    internal bool GloveSpeedApplied;

    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;

    public override void ResetEffects()
    {
        Insignia = Balloon = SniperScope = Ninja = GloveSpeedApplied = false;
    }

    public override void PostUpdateEquips()
    {
        // These vanilla effects are applied once, even when several accessories grant them.
        if (Player.skyStoneEffects)
            Player.GetAttackSpeed(DamageClass.Melee) -= 0.10f;
        if (Player.wereWolf)
            Player.GetAttackSpeed(DamageClass.Melee) -= 0.051f;
        if (Player.chiselSpeed)
            Player.pickSpeed += 0.10f;

        if (Balloon)
        {
            Player.jumpBoost = false;
            Player.jumpSpeedBoost += 0.75f;
        }
        if (Insignia)
        {
            // Vanilla checks this flag for both wings and rocket boots. Apply after wing slots resolve.
            Player.empressBrooch = false;
            Player.jumpSpeedBoost += 0.5f;
            Player.wingTimeMax = (int)(Player.wingTimeMax * 1.33f);
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Insignia && !Player.mount.Active)
            Player.runAcceleration *= 1.25f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (SniperScope)
            modifiers.CritDamage += 0.15f;
    }

    public override void Load()
    {
        if (!Main.dedServ)
            IL_Player.Hurt_PlayerDeathReason_int_int_refHurtInfo_bool_bool_int_bool_float_float_float += SkipRandomDodges;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            IL_Player.Hurt_PlayerDeathReason_int_int_refHurtInfo_bool_bool_int_bool_float_float_float -= SkipRandomDodges;
    }

    // Both vanilla random rolls precede ConsumableDodge. Filter only those two reads, keeping
    // the Brain item intact for the ordinary confusion effect in OnHurt_Part3.
    private static void SkipRandomDodges(ILContext il)
    {
        ILCursor cursor = new(il);
        cursor.GotoNext(i => i.MatchLdfld<Player>(nameof(Player.blackBelt)), i => i.MatchBrfalse(out _));
        cursor.Index++;
        cursor.EmitLdarg(0);
        cursor.EmitDelegate<Func<bool, Player, bool>>((belt, player) =>
            belt && !player.GetModPlayer<AccessoryBalancePlayer>().Ninja);
        cursor.GotoNext(i => i.MatchLdfld<Player>(nameof(Player.brainOfConfusionItem)), i => i.MatchBrfalse(out _));
        cursor.Index++;
        cursor.EmitDelegate<Func<Item, Item>>(item => item?.type == ItemID.BrainOfConfusion ? null : item);
    }

    public override bool ConsumableDodge(Player.HurtInfo info)
    {
        bool brain = Player.brainOfConfusionItem?.type == ItemID.BrainOfConfusion;
        if (Player.whoAmI != Main.myPlayer || !info.Dodgeable || (!Ninja && !brain) || Player.HasBuff<AccessoryDodgeCooldown>())
            return false;

        int threshold = (int)Math.Round(Player.statLifeMax2 * 0.05);
        if (info.Damage < threshold)
            return false;

        // Scale from 33% to 100% of 90 seconds between 5% and 50% max life lost.
        int range = Math.Max(1, (int)Math.Round(Player.statLifeMax2 * 0.45));
        float scale = Math.Clamp((info.Damage - threshold) / (float)range, 0f, 1f);
        float duration = 5400f * (Ninja && brain ? 0.85f : 1f);
        Player.AddBuff(ModContent.BuffType<AccessoryDodgeCooldown>(), (int)(duration * (0.33f + 0.67f * scale)));
        // A full debuff bar or an immunity must not grant unlimited dodges.
        if (!Player.HasBuff<AccessoryDodgeCooldown>())
            return false;
        if (Ninja)
            Player.NinjaDodge();
        if (brain)
            Player.BrainOfConfusionDodge();
        return true;
    }
}

public sealed class AccessoryDodgeCooldown : ModBuff
{
    public override bool IsLoadingEnabled(Mod mod) => VanillaBalanceSystem.Enabled;
    public override string LocalizationCategory => "AccessoryBalance";
    public override string Texture => $"Terraria/Images/Buff_{BuffID.ShadowDodge}";

    public override void SetStaticDefaults()
    {
        Main.debuff[Type] = true;
        Main.buffNoSave[Type] = true;
        BuffID.Sets.NurseCannotRemoveDebuff[Type] = true;
    }
}
