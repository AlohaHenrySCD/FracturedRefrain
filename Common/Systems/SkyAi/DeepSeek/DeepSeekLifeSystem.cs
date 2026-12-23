using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FracturedRefrain.Common.Players;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace FracturedRefrain.Common.Systems.SkyAi.DeepSeek;

public sealed class DeepSeekLifeSystem : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => SkyAiWorldSystem.ChallengeEnabled(SkyAiKind.DeepSeek);

    internal static bool Ready { get; private set; }
    private static SkyAiDeepSeekPlayer Current => SkyAiDeepSeekPlayer.Current;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        Ready = true;
        try
        {
            IL_Player.Heal += HookHeal;
            IL_Player.ApplyLifeAndOrMana += HookHeal;
            IL_Player.UpdateLifeRegen += HookHeal;
            IL_Player.UseHealthMaxIncreasingItem += HookHeal;
            IL_Projectile.VanillaAI += HookHeal;
            IL_MessageBuffer.GetData += HookHeal;
            IL_Player.Serialize += HookSave;
            DeepSeekLifeOverlay.Install();
        }
        catch (Exception ex)
        {
            Ready = false;
            Mod.Logger.Error("DeepSeek disabled because life hooks could not be installed.", ex);
        }
    }

    public override void Unload()
    {
        Ready = false;
        Current?.LeaveWorld();
        if (Main.dedServ)
            return;
        DeepSeekLifeOverlay.Remove();
        IL_Player.Serialize -= HookSave;
        IL_MessageBuffer.GetData -= HookHeal;
        IL_Projectile.VanillaAI -= HookHeal;
        IL_Player.UseHealthMaxIncreasingItem -= HookHeal;
        IL_Player.UpdateLifeRegen -= HookHeal;
        IL_Player.ApplyLifeAndOrMana -= HookHeal;
        IL_Player.Heal -= HookHeal;
    }

    private void Mismatch(ILContext il, string detail)
    {
        Ready = false;
        Mod.Logger.Error($"DeepSeek disabled: {il.Method.FullName}: {detail}");
    }

    private static Instruction Previous(Instruction instruction)
    {
        Instruction previous = instruction?.Previous;
        while (previous?.OpCode == OpCodes.Nop)
            previous = previous.Previous;
        return previous;
    }

    private void HookHeal(ILContext il)
    {
        // Each of these methods has exactly one statLife += amount (GetData: case 66).
        // Ignore compiler padding and recover the actual recipient, including remote leech targets.
        Instruction[] writes = il.Body.Instructions.Where(i =>
            i.MatchStfld<Player>(nameof(Player.statLife)) && Previous(i)?.OpCode == OpCodes.Add).ToArray();
        if (writes.Length != 1)
        {
            Mismatch(il, $"expected one additive statLife write, found {writes.Length}");
            return;
        }
        Instruction amount = Previous(Previous(writes[0]));
        Instruction read = Previous(amount);
        Instruction receiver = Previous(read);
        if (receiver?.OpCode == OpCodes.Dup)
            receiver = Previous(receiver);
        if (read == null || !read.MatchLdfld<Player>(nameof(Player.statLife)) || receiver == null ||
            !(amount.MatchLdarg(1) || amount.MatchLdloc(out int _) || amount.MatchLdcI4(1)))
        {
            Mismatch(il, "unrecognized statLife addition");
            return;
        }

        ILCursor cursor = new(il);
        cursor.Goto(writes[0], MoveType.After);
        // MonoMod turns an instance method into a static dynamic method with an explicit this.
        string self = il.Method.HasThis ? il.Method.DeclaringType.FullName : il.Method.Parameters[0].ParameterType.FullName;
        if (receiver.MatchLdarg(0) && self == typeof(Player).FullName)
            cursor.EmitLdarg(0);
        else if (receiver.MatchLdloc(out int slot) && il.Body.Variables[slot].VariableType.FullName == typeof(Player).FullName)
            cursor.EmitLdloc(slot);
        else
        {
            Mismatch(il, "unrecognized healing recipient");
            return;
        }
        cursor.EmitDelegate<Action<Player>>(Observe);
    }

    private static void Observe(Player player)
    {
        if (Current is { } current && current.Player == player)
            current.ObserveHeal();
    }

    private void HookSave(ILContext il)
    {
        Instruction[] reads = il.Body.Instructions.Where(i => i.MatchLdfld<Player>(nameof(Player.statLife))).ToArray();
        if (il.Method.Parameters.Count != 3 || il.Method.Parameters[0].ParameterType.FullName != typeof(PlayerFileData).FullName ||
            il.Method.Parameters[1].ParameterType.FullName != typeof(Player).FullName ||
            il.Method.Parameters[2].ParameterType.FullName != typeof(BinaryWriter).FullName ||
            reads.Length != 1 || Previous(reads[0])?.MatchLdarg(1) != true ||
            Previous(Previous(reads[0]))?.MatchLdarg(2) != true ||
            reads[0].Next?.MatchCallvirt<BinaryWriter>(nameof(BinaryWriter.Write)) != true ||
            reads[0].Next.Operand is not Mono.Cecil.MethodReference { Parameters.Count: 1 } write ||
            write.Parameters[0].ParameterType.FullName != typeof(int).FullName)
        {
            Mismatch(il, "expected a single BinaryWriter.Write(player.statLife)");
            return;
        }
        ILCursor cursor = new(il);
        // Replace ldfld itself. The delegate receives the Player, never a stale life value.
        cursor.Goto(reads[0]);
        cursor.Remove();
        // SerializedClone passes a dummy file without a Player and must see live HP.
        cursor.EmitLdarg(0);
        cursor.EmitDelegate<Func<Player, PlayerFileData, int>>((player, file) =>
            file.Player == player ? SkyAiDeepSeekPlayer.ReadSafeLifeForSerialize(player) : player.statLife);
    }

    // A transient zero must not mark the server's copy dead before the real PlayerDeathV2.
    public override bool HijackSendData(int whoAmI, int msgType, int remoteClient, int ignoreClient,
        NetworkText text, int number, float number2, float number3, float number4, int number5, int number6, int number7) =>
        msgType == MessageID.PlayerLifeMana && Main.netMode == NetmodeID.MultiplayerClient &&
        number == Main.myPlayer && Current is { Active: true } && Main.LocalPlayer.statLife <= 0;

    public override void PostUpdateProjectiles() => Current?.UpdateLife();
    public override void PostUpdateEverything() => Current?.UpdateLife(flush: true);
    public override void PreSaveAndQuit() => Current?.LeaveWorld();
    public override void OnWorldUnload() => Current?.LeaveWorld();

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Current is not { Active: true })
            return;
        int index = layers.FindIndex(layer => layer.Name == "Vanilla: Resource Bars");
        if (index >= 0)
            layers.Insert(index + 1, new LegacyGameInterfaceLayer("FracturedRefrain: DeepSeek Life",
                DeepSeekLifeOverlay.Draw, InterfaceScaleType.UI));
    }
}
