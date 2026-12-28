using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Players;

public sealed class MidnightTrainPlayer : ModPlayer
{
    private const string PendingKey = "MidnightTrainUnread";
    private const string ReadKey = "MidnightTrainRead";
    private readonly HashSet<Guid> pending = new();
    private readonly HashSet<Guid> read = new();
    private bool notified;
    private bool inspecting;
    private Guid world;

    internal bool Unread => pending.Contains(world);
    internal bool HasTicket => Unread || read.Contains(world);

    public override void SaveData(TagCompound tag)
    {
        if (pending.Count != 0)
            tag[PendingKey] = new List<Guid>(pending).ConvertAll(id => id.ToString("N"));
        if (read.Count != 0)
            tag[ReadKey] = new List<Guid>(read).ConvertAll(id => id.ToString("N"));
    }

    public override void LoadData(TagCompound tag)
    {
        Restore(pending, PendingKey);
        Restore(read, ReadKey);
        pending.ExceptWith(read);

        void Restore(HashSet<Guid> set, string key)
        {
            set.Clear();
            foreach (string raw in tag.GetList<string>(key))
                if (Guid.TryParseExact(raw, "N", out Guid id) && id != Guid.Empty)
                    set.Add(id);
        }
    }

    public override void OnEnterWorld()
    {
        notified = inspecting = false;
        world = Main.ActiveWorldFileData.UniqueId;
    }

    public override void PlayerDisconnect() => notified = false;

    public override void PostUpdate()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || notified || Main.dayTime || !NPC.downedBoss2 ||
            !Player.active || Player.dead || Player.ghost || !Player.mount.Cart || Math.Abs(Player.velocity.X) < 0.01f ||
            !ShatteredFirmamentSystem.InMainWorld ||
            (Main.netMode == NetmodeID.Server && Netplay.Clients[Player.whoAmI].State != 10))
            return;

        float travel = Player.position.X - Player.oldPosition.X;
        if (!(Math.Abs(travel) is >= 0.01f and <= 64f && travel * Player.velocity.X > 0f))
            return;

        notified = true;
        InvestigationWorldSystem.TryRecord(InvestigationClue.MidnightTrain);
        if (Main.netMode == NetmodeID.Server)
            PacketHandler.Notify(PacketType.MidnightTrain, Player.whoAmI);
        else
            ReceiveTicket();
    }

    internal void ReceiveTicket()
    {
        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer && world != Guid.Empty &&
            ShatteredFirmamentSystem.InMainWorld && !read.Contains(world))
            pending.Add(world);
    }

    internal void MarkRead()
    {
        if (pending.Remove(world))
            read.Add(world);
    }

    // World zoom is in effect here. Capture only the click on the stub and
    // its hold before vanilla also interacts with the rail underneath.
    public override void SetControls()
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer || !HasTicket)
            return;
        var ui = ModContent.GetInstance<MidnightTrainSystem>();
        if (ui.CapturesUse)
            Player.controlUseItem = false;
        if (!Main.mouseRight)
            inspecting = false;
        if (inspecting)
        {
            Player.controlUseTile = false;
            return;
        }
        if (!Player.mount.Cart || Player.velocity.LengthSquared() > 0.01f || Player.mouseInterface ||
            !ShatteredFirmamentSystem.InMainWorld)
            return;
        if (Vector2.DistanceSquared(Main.MouseWorld, Player.Center) > 64 * 64)
            return;

        if (ui.HoverCart(Player, Main.mouseRight && Player.controlUseTile && Player.releaseUseTile))
        {
            inspecting = true;
            Player.controlUseTile = false;
        }
    }
}
