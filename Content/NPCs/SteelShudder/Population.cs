using FracturedRefrain.Common.SteelShudder;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.SteelShudder;

internal sealed class EntryClerk() : SteelResident(0);
internal sealed class MallClerk() : SteelResident(1);
internal sealed partial class CameraClerk() : SteelResident(2)
{
    // Camera equipment can be registered in a separate partial without changing other shops.
    protected override bool HasShop => CameraStock != null;
    internal static System.Action<NPCShop> CameraStock;
    protected override void Stock(NPCShop shop) => CameraStock?.Invoke(shop);
    public override void Unload() => CameraStock = null;
}
internal sealed class ArmyDealer() : SteelResident(3);
internal sealed class RepairTech() : SteelResident(4);
internal sealed class StationAgent() : SteelResident(5);
internal sealed class DessertAuntie() : SteelResident(6);
internal sealed class WokChef() : SteelResident(7);
internal sealed class OfficeWorker() : SteelResident(8);
internal sealed class CourierRider() : SteelResident(9);
internal sealed class SecurityGuard() : SteelResident(10);
