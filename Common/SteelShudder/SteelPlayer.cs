using System.Collections.Generic;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Content.Items.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.SteelShudder;

internal sealed class SteelPlayer : ModPlayer
{
    internal (EntitySource_ItemUse_WithAmmo Source, int Type, SteelAttack Hit, ulong Tick)? Shot;
    internal (Item Weapon, SteelAttack Hit)? Swing;
    internal readonly Dictionary<int, SteelFlight> Contacts = new();
    internal bool SteelBanned, Warned, ReturnPending;
    internal byte Stage;
    internal int CaseId, Age;
    internal uint LastPhotoSequence;
    internal ulong NextCapture;
    private readonly Queue<(PhotoPacket Request, uint Tick)> photoSends = new();

    internal bool AllowPhoto(PhotoPacket request, uint now)
    {
        while (photoSends.TryPeek(out var head) && now - head.Tick >= 60)
            photoSends.Dequeue();
        if (photoSends.Count >= 12) return false;
        foreach (var entry in photoSends)
            if (entry.Request == request) return false;
        photoSends.Enqueue((request, now));
        return true;
    }

    internal byte Flags => (byte)((SteelBanned ? 1 : 0) | (Warned ? 2 : 0));
    internal static bool Night => SteelClock.Display >= SteelClock.Night;

    public override void Load()
    {
        On_Player.Spawn += Spawn;
        On_Player.ApplyVanillaHurtEffectModifiers += ApplyProtection;
        On_Player.OnHurt_Part2 += ShareDamage;
    }

    public override void Unload()
    {
        On_Player.Spawn -= Spawn;
        On_Player.ApplyVanillaHurtEffectModifiers -= ApplyProtection;
        On_Player.OnHurt_Part2 -= ShareDamage;
    }

    internal static void Spawn(On_Player.orig_Spawn orig, Player player, PlayerSpawnContext context)
    {
        orig(player, context);
        if (context == PlayerSpawnContext.RecallFromItem && Main.netMode != NetmodeID.MultiplayerClient &&
            SteelLawSystem.Active && player.GetModPlayer<SteelPlayer>() is { CaseId: > 0 } state)
            state.ResolveCase();
    }

    // PlayerDeathReason carries this byte through native HurtInfo even after the NPC slot
    // is reused. Lang prefers the NPC/projectile over SourceOtherIndex for death messages.
    internal const int Enforcement = 253;
    private static bool IsEnforcement(PlayerDeathReason source) => source?.SourceOtherIndex == Enforcement &&
        (source.SourceNPCIndex >= 0 || source.SourceProjectileLocalIndex >= 0);

    internal static void ApplyProtection(On_Player.orig_ApplyVanillaHurtEffectModifiers orig, Player player,
        ref Player.HurtModifiers modifiers)
    {
        if (!IsEnforcement(modifiers.DamageSource))
        {
            orig(player, ref modifiers);
            return;
        }
        bool defended = player.defendedByPaladin;
        try
        {
            player.defendedByPaladin = false;
            orig(player, ref modifiers);
        }
        finally { player.defendedByPaladin = defended; }
    }

    // The shield wearer runs this part on their own client, without ModifyHurt.
    internal static void ShareDamage(On_Player.orig_OnHurt_Part2 orig, Player player, Player.HurtInfo info)
    {
        if (!IsEnforcement(info.DamageSource))
        {
            orig(player, info);
            return;
        }
        bool defended = player.defendedByPaladin;
        try
        {
            player.defendedByPaladin = false;
            orig(player, info);
        }
        finally { player.defendedByPaladin = defended; }
    }

    public override void SaveData(TagCompound tag)
    {
        if (SteelBanned) tag["SteelBanned"] = true;
        if (Warned) tag["Warned"] = true;
    }

    public override void LoadData(TagCompound tag)
    {
        SteelBanned = tag.GetBool("SteelBanned");
        Warned = tag.GetBool("Warned");
    }

    internal void Merge(byte flags)
    {
        SteelBanned |= (flags & 1) != 0;
        Warned |= (flags & 2) != 0;
    }

    internal void ClearCase()
    {
        Shot = null;
        Swing = null;
        Contacts.Clear();
        CaseId = Age = Stage = 0;
        ReturnPending = false;
    }

    public override void PlayerDisconnect()
    {
        ClearCase();
        LastPhotoSequence = 0;
        NextCapture = 0;
        photoSends.Clear();
        if (Main.netMode == NetmodeID.Server) SteelNetwork.ReapPrints(Player);
        // On a dedicated server the next occupant of this slot has a different profile.
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer)
            SteelBanned = Warned = false;
    }

    public override void OnEnterWorld()
    {
        ClearCase();
        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer && SteelLawSystem.Active)
            SteelNetwork.Profile(this);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.Server && SteelLawSystem.Active)
            SteelNetwork.Status(this, toWho);
    }

    internal void OpenCase()
    {
        if (CaseId != 0 || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        SteelBanned = Warned = true;
        CaseId = SteelLawSystem.NextId();
        Stage = 1;
        Age = 0;
        SteelNetwork.Status(this);
    }

    internal void ResolveCase()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        ClearCase();
        ReturnPending = Player.dead || Player.ghost;
        SteelNetwork.Status(this);
        if (!ReturnPending)
            Player.GetModPlayer<HarborPlayer>().Shore(0);
    }

    // Called before the harbor normalizes coordinates or bounces an unregistered indoor visit.
    internal bool CorrectVisit(HarborPlayer visit, Point tile)
    {
        if (ReturnPending || CaseId != 0 && (visit.Region != SteelMap.Region || visit.Sailing ||
            (visit.Room < 0 ? Player.Center.X / 16 is <= SteelMap.Coast or >= SteelMap.Quay :
                !SteelRooms.Contains(visit.Room) || !SteelRooms.Interior(visit.Room).Contains(tile))))
        {
            ResolveCase();
            return true;
        }
        if (SteelBanned && CaseId == 0 && (visit.Region == SteelMap.Region || SteelRooms.Contains(visit.Room) ||
            tile.X is >= SteelMap.West and < SteelMap.East && tile.Y is >= HarborMap.Ceiling and < HarborMap.Floor))
        {
            visit.Shore(0);
            return true;
        }
        return false;
    }

    public override void PostUpdate()
    {
        Shot = null;
        if (Player.itemAnimation <= 0) Swing = null;
        foreach (var (identity, flight) in Contacts)
            if (!flight.Recent) Contacts.Remove(identity);
    }

    public override void UpdateDead()
    {
        if (CaseId != 0 && SteelLawSystem.Active && Main.netMode != NetmodeID.MultiplayerClient)
            ResolveCase();
    }

    internal void Advance(HarborPlayer visit)
    {
        if (Player.dead || Player.ghost)
        {
            if (CaseId != 0) ResolveCase();
            return;
        }
        if (CorrectVisit(visit, Player.Center.ToTileCoordinates()) || visit.Region != SteelMap.Region || visit.Sailing)
            return;
        if (!Warned)
        {
            Warned = true;
            if (Main.netMode == NetmodeID.SinglePlayer)
                ShowTicket();
            SteelNetwork.Status(this);
        }
        if (CaseId == 0)
            return;
        Age++;
        if (visit.Room >= 0 && Age >= 120)
            visit.Leave();
        byte next = SteelLawSystem.Level(Age);
        if (Stage != next)
        {
            Stage = next;
            SteelNetwork.Status(this);
        }
    }

    internal static void ShowTicket() => Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.SteelShudder.Ticket"), Color.Gold);

    public override bool CanBuyItem(NPC vendor, Item[] shopInventory, Item item) =>
        vendor?.ModNPC is not SteelResident clerk || clerk.CanServe(Player) &&
        (item.ModItem is not MidnightChowFun || Night);

    public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item) =>
        vendor?.ModNPC is not SteelResident clerk || clerk.CanServe(Player);
}
