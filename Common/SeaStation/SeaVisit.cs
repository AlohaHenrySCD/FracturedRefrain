using System;
using System.IO;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.SeaStation;

public sealed class SeaVisit : ModSystem
{
    internal const int Center = 1200, Deck = 280;
    internal const int Period = 40 * 60 * 60, Arrival = 75_000;
    internal static ISeaJourney Journey;
    public static bool Inside => Journey?.Inside == true;
    internal static ModKeybind Visit, Closer, Further;
    internal static int Ticks { get; private set; }
    internal static float Hour => Ticks / 1200f;
    internal static float WaveTime => ((Ticks - Arrival) % 1080 / 60f + 20.25f) % 18;
    internal static string Text(string key) => Language.GetTextValue("Mods.FracturedRefrain.SeaStation." + key);

    public override void Load()
    {
        Visit = KeybindLoader.RegisterKeybind(Mod, "SeaVisitPhoto", Keys.K);
        Closer = KeybindLoader.RegisterKeybind(Mod, "SeaCloser", Keys.PageUp);
        Further = KeybindLoader.RegisterKeybind(Mod, "SeaFurther", Keys.PageDown);
    }

    public override void Unload() => Visit = Closer = Further = null;

    internal static void Cross(Player player)
    {
        if (Main.gameMenu || Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer)
            return;
        if (!Inside)
        {
            string failure = Journey == null ? "Missing" : !Journey.AtHome ? "HomeOnly" :
                Visuals.SceneVisualArbitration.HasActiveBoss ? "Busy" :
                !player.active || player.dead || !LucidSnapshotPlayer.HasLucidCaseEquipped(player) ? "Equip" : null;
            if (failure != null)
            {
                Main.NewText(Text(failure), Color.LightSteelBlue);
                return;
            }
        }
        if (Main.mouseItem.IsAir && !Main.editChest && !Main.editSign)
            ModContent.GetInstance<SeaPassage>().Begin();
    }

    public override void OnWorldLoad() => Ticks = Arrival;
    public override void OnWorldUnload() => Ticks = 0;

    public override void PostUpdateEverything()
    {
        if (!Inside) return;
        Ticks = (Ticks + 1) % Period;
        if (Main.netMode == NetmodeID.Server && Ticks % 3600 == 0)
            NetMessage.SendData(MessageID.WorldData);
    }

    // A world-data snapshot also reaches late joiners; there is no per-frame traffic.
    public override void NetSend(BinaryWriter writer) => writer.Write(Inside ? Ticks : -1);
    public override void NetReceive(BinaryReader reader)
    {
        int value = reader.ReadInt32();
        if ((uint)value < Period) Ticks = value;
    }
}

public sealed class SeaStationCommand : ModCommand
{
    public override string Command => "seastation";
    public override CommandType Type => CommandType.Chat;
    public override string Description => SeaVisit.Text("Command");
    public override void Action(CommandCaller caller, string input, string[] args) => SeaVisit.Cross(caller.Player);
}

public sealed class SeaWalker : ModPlayer
{
    internal const int HoldTime = 48;
    internal int Hold { get; private set; }
    private bool armed;

    public override void OnEnterWorld()
    {
        Hold = 0;
        armed = false;
    }

    public override void ProcessTriggers(TriggersSet triggers)
    {
        if (Main.netMode == NetmodeID.Server || Player.whoAmI != Main.myPlayer) return;
        var key = SeaVisit.Visit;
        if (!key.Current || Main.gameMenu || !Main.instance.IsActive || Main.blockInput ||
            Main.drawingPlayerChat || Main.editSign || Main.editChest || Main.mapFullscreen ||
            Player.dead || (!SeaVisit.Inside && !LucidSnapshotPlayer.HasLucidCaseEquipped(Player)))
        {
            Hold = 0;
            armed = false;
            return;
        }
        if (key.JustPressed) armed = true;
        if (!armed || ++Hold < HoldTime) return;
        Hold = 0;
        armed = false;
        SeaVisit.Cross(Player);
    }

    public override bool CanUseItem(Item item)
    {
        if (!SeaVisit.Inside) return true;
        // Use the native placement, mining and item-consumption paths, including
        // modded blocks, furniture and containers. Keep combat and summons off.
        return item.createTile > -1 || item.createWall > WallID.None || item.pick > 0 || item.axe > 0 || item.hammer > 0
            || item.type is ItemID.Paintbrush or ItemID.PaintRoller or ItemID.PaintScraper
                or ItemID.SpectrePaintbrush or ItemID.SpectrePaintRoller or ItemID.SpectrePaintScraper
                or ItemID.Wrench or ItemID.BlueWrench or ItemID.GreenWrench or ItemID.YellowWrench
                or ItemID.MulticolorWrench or ItemID.WireCutter or ItemID.ActuationRod;
    }

    public override void PreUpdateMovement()
    {
        if (!SeaVisit.Inside || Player.dead || Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI != Main.myPlayer)
            return;
        if (Player.mount.Active) Player.mount.Dismount(Player);
        Player.gravDir = 1f;
        Player.noFallDmg = true;
        Player.velocity.X = Math.Clamp(Player.velocity.X, -5f, 5f);
        float margin = (SeaVisit.Center - 108) * 16;
        Player.position.X = Math.Clamp(Player.position.X, margin, Main.maxTilesX * 16f - margin - Player.width);
        float y = SeaVisit.Deck * 16 - Player.height;
        float ceiling = (SeaVisit.Deck - 87) * 16;
        if (Player.position.Y < ceiling)
        {
            Player.position.Y = ceiling;
            Player.velocity.Y = Math.Max(0, Player.velocity.Y);
        }
        if (Player.position.Y > y + 16)
        {
            Player.position.Y = y;
            Player.velocity.Y = 0f;
        }
    }
}

public sealed class SeaQuiet : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        if (SeaVisit.Inside) maxSpawns = 0;
    }
}
