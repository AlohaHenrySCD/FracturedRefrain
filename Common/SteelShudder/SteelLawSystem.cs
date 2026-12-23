using System;
using FracturedRefrain.Common.Harbor;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SteelShudder;

internal sealed class SteelLawSystem : ModSystem
{
    internal static bool Active => HarborMap.Active && HarborSystem.HasSteel;
    private static int serial;
    internal static int NextId() => serial = serial % 0xffffff + 1; // exact even in ai[] floats
    internal static byte Alert { get; private set; }
    internal static int AlertAge { get; private set; }
    internal static byte Level(int age) => (byte)(age < 1200 ? 1 : age < 3000 ? 2 : 3);
    internal static bool Targets(Player p, int owner, int id) => Active && p.active && !p.dead && !p.ghost &&
        p.whoAmI == owner && id > 0 && p.GetModPlayer<SteelPlayer>().CaseId == id &&
        p.GetModPlayer<HarborPlayer>() is { Region: SteelMap.Region, Room: -1, Sailing: false, InHarbor: true } &&
        p.Center.X / 16 is > SteelMap.Coast and < SteelMap.Quay && p.Center.Y / 16 is >= HarborMap.Ceiling and < HarborMap.Floor;

    public override void ClearWorld()
    {
        AlertAge = Alert = 0;
        foreach (Player p in Main.ActivePlayers)
            if (p.TryGetModPlayer(out SteelPlayer s)) s.ClearCase();
    }

    public override void PostUpdatePlayers()
    {
        if (!Active || Main.gameMenu && Main.netMode != NetmodeID.Server) return;
        byte highest = 0;
        foreach (Player p in Main.ActivePlayers)
        {
            if (Main.netMode == NetmodeID.Server && Netplay.Clients[p.whoAmI].State != 10) continue;
            var s = p.GetModPlayer<SteelPlayer>();
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                s.Advance(p.GetModPlayer<HarborPlayer>());
                if (Targets(p, p.whoAmI, s.CaseId) && (s.Age % 60 == 1 || s.Age is 120 or 1200 or 3000))
                    Reinforce(s);
            }
            highest = Math.Max(highest, s.Stage);
        }
        if (Alert == highest)
        {
            if (highest != 0) AlertAge++;
            return;
        }
        Alert = highest;
        AlertAge = 0;
        if (Main.netMode != NetmodeID.Server && Main.LocalPlayer.GetModPlayer<HarborPlayer>().Region == SteelMap.Region)
            Main.NewText(Language.GetTextValue("Mods.FracturedRefrain.SteelShudder.Alert" + highest), Color.OrangeRed);
    }

    private static void Reinforce(SteelPlayer s)
    {
        Span<int> have = stackalloc int[5];
        have.Clear();
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is SteelUnit unit && unit.Targets(s.Player))
                have[unit.Kind]++;
        ReadOnlySpan<int> quota = s.Stage switch
        {
            1 => [2, 0, 0, 0, 0],
            2 => [2, 2, 1, 0, 0],
            _ => [2, 3, 1, 2, 1]
        };
        for (int kind = 0; kind < quota.Length; kind++)
        for (int n = have[kind]; n < quota[kind]; n++)
        {
            bool air = kind is 2 or 4;
            float side = (n + kind + s.CaseId) % 2 == 0 ? 1 : -1;
            float x = Math.Clamp(s.Player.Center.X + side * (500 + kind * 58), 1582 * 16, 2130 * 16);
            int slot = NPC.NewNPC(Entity.GetSource_TownSpawn(), (int)x,
                air ? (int)s.Player.Center.Y - 280 : HarborMap.Ground * 16, SteelUnit.Types[kind],
                ai0: s.Player.whoAmI, ai1: s.CaseId, ai2: n * 15, ai3: side);
            if (slot >= Main.maxNPCs) return;
            Main.npc[slot].netUpdate = true;
        }
    }
}
