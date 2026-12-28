using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Layout = FracturedRefrain.Common.StarSeaPort.StarSeaPortPrototypeBuilder.Layout;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class PortPrototypeCommand : ModCommand
{
    private const string Key = "Mods.FracturedRefrain.StarSeaPort.";
    public override CommandType Type => CommandType.World;
    public override string Command => "portproto";
    public override bool IsCaseSensitive => true;
    public override string Usage => "/portproto [build|plot|full|hill|cliff|kit|name <ship>|rebuild]";
    public override string Description => Language.GetTextValue(Key + "Description");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || caller.Player is not { active: true, dead: false } player)
            return;

        if (args.Length > 0)
            args[0] = args[0].ToLowerInvariant();
        switch (args)
        {
            case ["rebuild"]:
                Reply(Systems.ShatteredFirmamentSystem.ForceRebuildFirmament() ? "Rebuilt" : "RebuildFirmamentOnly");
                break;
            case ["name", ..]:
                string name = string.Join(" ", args, 1, args.Length - 1).Trim();
                Reply(ShipyardUpgradeRegistry.Rename(player, name) ? "ShipNamed" : "ShipNameHelp", name);
                break;
            case ["kit"]:
                var source = new EntitySource_Misc(Command);
                foreach (PortItem item in Mod.GetContent<PortItem>())
                {
                    int slot = player.QuickSpawnItem(source, item.Type, 999);
                    if (Main.netMode == NetmodeID.Server && slot < Main.maxItems && Main.item[slot].type == item.Type)
                    {
                        Main.item[slot].playerIndexTheItemIsReservedFor = player.whoAmI;
                        NetMessage.SendData(MessageID.ItemOwner, number: slot);
                    }
                }
                Reply("Kit");
                break;
            case [] or ["build"]:
                Build(Layout.Houses);
                break;
            case ["plot" or "foundation"]:
                Build(Layout.Plot);
                break;
            case ["full" or "district"]:
                Build(Layout.District);
                break;
            case ["hill" or "cliff"]:
                Build(Layout.Hill);
                break;
            default:
                caller.Reply(Usage);
                break;
        }

        void Build(Layout layout)
        {
            var site = new StarSeaPortPrototypeBuilder(player, layout);
            Rectangle area = site.Bounds;
            if (!site.TryBuild(out int homes))
                Reply(layout == Layout.Plot ? "PlotBlocked" : "Blocked", area.Width, area.Height);
            else if (layout == Layout.Plot)
                Reply("PlotBuilt", area.X, area.Y);
            else if (layout == Layout.Hill)
                Reply("HillBuilt", area.X, area.Y, homes);
            else
                Reply(layout == Layout.District ? "DistrictBuilt" : "Built", area.X, area.Y, homes);
        }

        void Reply(string message, params object[] args)
        {
            if (Main.netMode == NetmodeID.Server)
                ChatHelper.SendChatMessageToClient(NetworkText.FromKey(Key + message, args), Color.Wheat, player.whoAmI);
            else
                caller.Reply(Language.GetTextValue(Key + message, args));
        }
    }
}

public sealed class PortDockCommand : ModCommand
{
    public override CommandType Type => CommandType.Chat;
    public override string Command => "portdock";
    public override string Description => PortResident.Text("ToggleDock");
    public override void Action(CommandCaller caller, string input, string[] args) =>
        caller.Reply(PortView.ToggleCanvas(), Color.Wheat);
}
