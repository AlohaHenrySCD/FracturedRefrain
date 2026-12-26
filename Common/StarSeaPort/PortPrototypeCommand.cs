using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.StarSeaPort;

public sealed class PortPrototypeCommand : ModCommand
{
    private const string Key = "Mods.FracturedRefrain.StarSeaPort.";
    public override CommandType Type => CommandType.World;
    public override string Command => "portproto";
    public override string Usage => "/portproto [build|kit]";
    public override string Description => Language.GetTextValue(Key + "Description");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || caller.Player is not { active: true, dead: false } player)
            return;

        switch (args)
        {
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
                var site = new StarSeaPortPrototypeBuilder(player);
                if (site.TryBuild(out int homes))
                    Reply("Built", site.Left, site.Top - 9, homes);
                else
                    Reply("Blocked");
                break;
            default:
                caller.Reply(Usage);
                break;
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
