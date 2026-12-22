using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Commands;

public sealed class SatelliteCommand : ModCommand
{
    public override CommandType Type => CommandType.World | CommandType.Console;
    public override string Command => "satellite";
    public override string Usage => "/satellite [status|toggle|on|off]";
    public override string Description => Language.GetTextValue(ShatteredFirmamentSystem.TextKey + "SatelliteCommand");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (!ShatteredFirmamentSystem.InFirmament)
        {
            Reply(caller, "SatelliteWorld");
            return;
        }

        switch (args)
        {
            case [] or ["status"]:
                break;
            case ["toggle"]:
                ShatteredFirmamentSystem.SetSatelliteForTesting(!ShatteredFirmamentSystem.DownedSkySatellite);
                break;
            case ["on"] or ["off"]:
                ShatteredFirmamentSystem.SetSatelliteForTesting(args[0] == "on");
                break;
            default:
                caller.Reply(Usage);
                return;
        }
        Reply(caller, ShatteredFirmamentSystem.DownedSkySatellite ? "SatelliteOn" : "SatelliteOff");
    }

    private static void Reply(CommandCaller caller, string key)
    {
        key = ShatteredFirmamentSystem.TextKey + key;
        if (Main.netMode == NetmodeID.Server && caller.Player is { active: true })
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(key), Color.Cyan, caller.Player.whoAmI);
        else
            caller.Reply(Language.GetTextValue(key));
    }
}
