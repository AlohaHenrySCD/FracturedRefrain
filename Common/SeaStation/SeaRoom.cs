using System;
using FracturedRefrain.Content.SeaStation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

// The room occupies the existing hut. The facade and zoom belong to the
// viewer; position, direction and sitting use the normal player updates.
public sealed class SeaRoom : ModPlayer
{
    internal const int Door = SeaVisit.Center + 59;
    internal const int Floor = SeaVisit.Deck - 1;
    internal const int LeftSeat = Door + 3, RightSeat = Door + 7;
    internal static Texture2D Art => ModContent.Request<Texture2D>(
        "FracturedRefrain/Assets/Backgrounds/SeaStation/CabinInside", AssetRequestMode.ImmediateLoad).Value;
    internal static SeaRoom Local => Main.LocalPlayer.GetModPlayer<SeaRoom>();
    internal bool Indoors { get; private set; }

    public override void OnEnterWorld() => Indoors = false;
    public override void UpdateDead() => Indoors = false;

    internal bool AtDoor => SeaVisit.Inside && Player.active && !Player.dead &&
        Math.Abs(Player.Bottom.X - Door * 16) <= 5 * 16 &&
        Math.Abs(Player.Bottom.Y - Floor * 16) <= 32;

    internal bool Doorway(int i, int j) => AtDoor && j >= SeaVisit.Deck - 5 &&
        i >= Door - 4 && i <= Door + (Indoors ? 1 : 2);

    internal static int SeatAt(int i, int j)
    {
        if (j < Floor - 3 || j >= Floor) return -1;
        if (i == LeftSeat || i == LeftSeat - 1) return LeftSeat;
        if (i == RightSeat || i == RightSeat - 1) return RightSeat;
        return -1;
    }

    internal bool CanUse(int i, int j) => Doorway(i, j) ||
        (Indoors && SeatAt(i, j) >= 0 && Player.IsWithinSnappngRangeToTile(i, j, PlayerSittingHelper.ChairSittingMaxDistance));

    internal bool Use(int i, int j)
    {
        if (Main.netMode == NetmodeID.Server || !SeaVisit.Inside || !CanUse(i, j)) return false;
        Player.GamepadEnableGrappleCooldown();
        if (Doorway(i, j))
            Toggle();
        else
            Player.sitting.SitDown(Player, SeatAt(i, j), Floor - 1);
        return true;
    }

    private void Toggle()
    {
        if (!AtDoor) return;
        Player.sitting.SitUp(Player);
        Indoors = !Indoors;
        Player.velocity = Vector2.Zero;
        Player.Bottom = new Vector2(Door * 16 + (Indoors ? 24 : -48), (Indoors ? Floor : SeaVisit.Deck) * 16);
        Player.ChangeDir(Indoors ? 1 : -1);
    }

    public override void ProcessTriggers(Terraria.GameInput.TriggersSet triggers)
    {
        if (!AtDoor || Player.whoAmI != Main.myPlayer || Main.drawingPlayerChat || Main.blockInput || Main.editSign || Main.editChest) return;
        if (Terraria.GameInput.PlayerInput.Triggers.JustPressed.Up &&
            Main.tile[Door, Floor - 1].TileType == ModContent.TileType<SeaCabin>())
            Toggle();
    }

    public override void PostUpdate()
    {
        // The sill is above the walkable deck. Cancel vanilla step smoothing
        // while we hold the visitor on the raised floor.
        if (Indoors && SeaVisit.Inside && Player.whoAmI == Main.myPlayer)
            Player.gfxOffY = 0;
    }

    public override void PreUpdateMovement()
    {
        if (!Indoors || Player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server) return;
        if (!SeaVisit.Inside || Player.dead || Math.Abs(Player.Bottom.X - Door * 16) > 10 * 16)
        {
            Indoors = false;
            return;
        }

        // The raised threshold only applies to visitors who went inside.
        // A passer-by can still use the entire length of the seawall.
        if (Player.Bottom.X <= Door * 16 + 11 && Player.velocity.X < 0)
        {
            Toggle();
            return;
        }
        float x = Math.Clamp(Player.Bottom.X, Door * 16 + 10, Door * 16 + 124);
        Player.Bottom = new Vector2(x, Floor * 16);
        Player.velocity.X = Math.Clamp(Player.velocity.X, -2.2f, 2.2f);
        Player.velocity.Y = 0;
    }
}
