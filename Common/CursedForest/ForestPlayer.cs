using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using static FracturedRefrain.Common.CursedForest.ForestMap;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestPlayer : ModPlayer
{
    private const int DrainTime = 36;
    private int wetTicks, washTicks, outside, transit;
    private bool crossed, inShaft, climbed, inBattle, hadFlight, returning;
    internal bool ReachedCanopy => climbed;

    public override void OnEnterWorld()
    {
        ResetVisit();
        if (ForestWorld.Active)
            Main.NewText(Language.GetTextValue(ForestWorld.Key + (ForestWorld.Resolved ? "Bridge" : "Shore")),
                new Color(255, 199, 127));
    }

    public override void OnRespawn()
    {
        // Spawn_SetPosition runs after this hook. Move once, in the server's next update.
        bool madeCrossing = crossed;
        ResetVisit();
        returning = ForestWorld.Active && !ForestWorld.Resolved && madeCrossing;
    }

    private void ResetVisit()
    {
        wetTicks = washTicks = outside = transit = 0;
        crossed = inShaft = climbed = inBattle = hadFlight = returning = false;
    }

    private bool AtBasin => ForestJourney.Reached(ForestBeat.Crown) && Math.Abs(Player.Center.X - Feet(Altar).X) < 5.5f * 16 &&
        Player.Bottom.Y > Canopy * 16 + 2 && Player.Bottom.Y < (Canopy + 4) * 16;
    private bool InMarsh => Player.Center.X < TunnelRight * 16 && Player.Bottom.Y > WaterLine * 16 + 2 && Player.wet &&
        Player.Center.Y < (PoolBottom + 2) * 16;

    // The server sees position and water, not the local player's breath gauge.
    // Crossing under the trunk completes the drain even with gills or a fast dash.
    internal bool Explore(bool marked)
    {
        if (returning)
        {
            returning = false;
            crossed = true;
            inBattle = ForestWorld.Fighting;
            MoveTo(Player, ForestJourney.Reached(ForestBeat.Stag) ? Feet(Mask) :
                ForestJourney.Reached(ForestBeat.Ferry) ? Feet(1043) : Feet(1163));
            return marked;
        }
        if (ForestWorld.Fighting)
        {
            if (!inBattle && !InArena(Player.Center))
                ReturnToTree(Player);
            inBattle = crossed = true;
            return marked;
        }
        inBattle = false;
        if (transit > 0)
            transit--;
        if (transit > 0)
            return marked;

        Point p = Player.Center.ToTileCoordinates();
        if (p.X >= TunnelRight)
            crossed = false;
        if (p.X >= East - 6 && p.X <= East + 6 && p.Y >= WaterLine + 5 && p.Y < PoolBottom)
        {
            crossed = true;
            marked = true;
        }
        if (p.X < East - 6 && !crossed)
        {
            MoveTo(Player, Feet(TunnelRight + 5));
            return marked;
        }
        // The gates have real doors. This also handles grappling over the arch,
        // high-speed dashes and teleports that would land beyond either encounter.
        if (p.X < ForestFerry.GateX && !ForestJourney.Reached(ForestBeat.Ferry))
        {
            MoveTo(Player, Feet(1043));
            return marked;
        }
        if (p.X < 893 && !ForestJourney.Reached(ForestBeat.Stag))
        {
            MoveTo(Player, Feet(905, 448));
            return marked;
        }
        if (p.X <= West)
        {
            MoveTo(Player, Feet(West + 16));
            return marked;
        }

        TrackAscent(p);
        if (p.Y < Canopy + 8 && !climbed)
        {
            MoveTo(Player, Feet(p.X >= East ? Shore : ForestJourney.Reached(ForestBeat.Stag) ? Mask :
                ForestJourney.Reached(ForestBeat.Ferry) ? 1043 : 1163));
            return marked;
        }

        if (!marked)
        {
            wetTicks = InMarsh ? wetTicks + 1 : 0;
            if (wetTicks >= DrainTime)
                marked = true;
        }
        washTicks = marked && AtBasin ? washTicks + 1 : 0;
        if (washTicks >= 30)
        {
            washTicks = wetTicks = 0;
            return false;
        }
        return marked;
    }

    internal static void ReturnToTree(Player player) => MoveTo(player, Feet(Mask));

    // A wormhole potion can put a teammate at the upper door without calling
    // CanBeTeleportedTo. Only grant access after entering the lower shaft.
    private void TrackAscent(Point p)
    {
        if (p.Y > Canopy + 32)
            climbed = false;
        if (Math.Abs(p.X - Hollow) > 8 || p.Y > Floor - 10)
            inShaft = false;
        else if (p.Y >= Floor - 40)
            inShaft = true;
        else if (inShaft && p.Y <= Canopy + 12)
            climbed = true;
    }

    internal static void MoveTo(Player player, Vector2 feet)
    {
        Vector2 at = feet - new Vector2(player.width / 2f, player.height);
        if (Main.netMode == NetmodeID.Server)
            RemoteClient.CheckSection(player.whoAmI, at);
        player.GetModPlayer<ForestPlayer>().transit = 15;
        player.RemoveAllGrapplingHooks();
        player.velocity = Vector2.Zero;
        player.Teleport(at, TeleportationStyleID.DebugTeleport);
        player.fallStart = player.fallStart2 = (int)at.Y / 16;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, player.whoAmI,
                at.X, at.Y, TeleportationStyleID.DebugTeleport);
    }

    public override void PostUpdateEquips()
    {
        if (!ForestWorld.Active)
            return;
        int bells = ForestChimes.Ringing;
        if ((bells & 1) != 0)
            Player.lifeRegen += 4;
        if ((bells & 2) != 0)
            Player.statDefense += 8;
        if ((bells & 4) != 0)
            Player.moveSpeed += .15f;
    }

    public override void PostUpdateMiscEffects()
    {
        if (!ForestWorld.Active || ForestWorld.Resolved)
            return;
        Player.noFallDmg = true;
        if (ForestWorld.Fighting)
        {
            if (!hadFlight)
                Player.RefreshMovementAbilities();
            // All of the perches have receded. Keep equipped wings aloft without
            // changing their speed, granting extra dashes or cancelling the tide.
            if (Player.wingsLogic > 0 && Player.wingTimeMax > 0 && InArena(Player.Center))
                Player.wingTime = Player.wingTimeMax;
            hadFlight = true;
            return;
        }
        hadFlight = false;
        bool overSpring = Math.Abs(Player.Center.X - Feet(Altar).X) < 7 * 16 &&
            Player.Bottom.Y <= (Canopy + 4) * 16;
        if (Player.Bottom.Y >= WaterLine * 16 - 8 || overSpring)
        {
            // Water-walking boots must allow both the dive and the bath.
            Player.waterWalk = Player.waterWalk2 = false;
            Player.accFlipper = true;
        }
        if (!ForestWorld.Cursed)
            return;
        Player.wingsLogic = Player.rocketBoots = Player.rocketTime = 0;
        Player.wingTime = 0;
        Player.empressBrooch = false;
        if (Player.mount.Active)
            Player.mount.Dismount(Player);
    }

    public override void PreUpdateMovement()
    {
        if (!ForestWorld.Active || ForestWorld.Fighting || ForestWorld.Resolved)
            return;
        // No invisible ceiling across the rope shaft. Outside it, stop grapples and
        // boosts just below the canopy. The server checks actual landing positions too.
        Point p = Player.Center.ToTileCoordinates();
        TrackAscent(p);
        if (!climbed && !inShaft && p.Y >= Canopy + 8 && Player.Center.Y + Player.velocity.Y < (Canopy + 9) * 16)
        {
            Player.RemoveAllGrapplingHooks();
            Player.velocity.Y = Math.Max(0, Player.velocity.Y);
        }
    }

    public override bool CanBeTeleportedTo(Vector2 position, string context) =>
        !ForestWorld.Active || ForestWorld.Resolved || ForestWorld.Fighting && InArena(position + Player.Size / 2);

    public override void PostUpdate()
    {
        if (!ForestWorld.Active || ForestWorld.Resolved || Player.whoAmI != Main.myPlayer)
            return;
        if (ForestWorld.Fighting)
        {
            if (Player.talkNPC >= 0)
                Player.SetTalkNPC(-1);
            if (InArena(Player.Center))
                outside = 0;
            else
            {
                if (++outside == 1)
                    Main.NewText(Language.GetTextValue(ForestWorld.Key + "Boundary"), Color.OrangeRed);
                if (outside >= 120)
                    Player.KillMe(PlayerDeathReason.ByCustomReason(
                        NetworkText.FromKey(ForestWorld.Key + "Consumed", Player.name)), 9999, 0);
            }
            return;
        }
        outside = 0;
        if (ForestWorld.Cursed)
            Player.AddBuff(ModContent.BuffType<ForestMark>(), 3, quiet: true);
        if (InMarsh)
        {
            // The client can run out of air before the server confirms the mark.
            // This water takes the last breath instead of dealing drowning damage.
            Player.breathCD = 0;
            Player.breath = ForestWorld.Marked(Player) ? 0 :
                Math.Max(0, Player.breath - (Player.breathMax + DrainTime - 1) / DrainTime - 3);
        }
        else if (AtBasin)
            Player.breath = Player.breathMax;
    }

    public override void UpdateBadLifeRegen()
    {
        if (ForestWorld.Active && ForestWorld.Fighting && outside > 0)
        {
            Player.lifeRegenTime = 0;
            Player.lifeRegen = Math.Min(0, Player.lifeRegen) - 360;
        }
    }
}
