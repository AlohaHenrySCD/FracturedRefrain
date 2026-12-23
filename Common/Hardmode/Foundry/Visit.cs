using FracturedRefrain.Common.Hardmode.Foundry;
using Terraria;

namespace FracturedRefrain.Common.Hardmode;

public sealed partial class Expedition
{
    static partial void Visit(Player player, ExpeditionAction action, byte data, int x, int y)
    {
        switch (action)
        {
            case ExpeditionAction.Deploy:
                FoundryWorld.Deploy(player, data, x, y);
                break;
            case ExpeditionAction.Workshop:
                Workshop.Operate(player, data, x, y);
                break;
            case ExpeditionAction.Refit:
                Grimm.Refit(player, data, x, y);
                break;
        }
    }
}
