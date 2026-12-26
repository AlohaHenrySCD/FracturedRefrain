using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town.StarSeaPort;

[AutoloadHead]
public sealed class PortMasonNPC : PortResident
{
    public override void SetChatButtons(ref string button, ref string button2)
    {
        button = Text("Materials");
        button2 = Text("Furniture");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop) =>
        shop = firstButton ? "Materials" : "Furniture";

    public override void AddShops()
    {
        var materials = new NPCShop(Type, "Materials");
        var furniture = new NPCShop(Type, "Furniture");
        foreach (PortItem item in Mod.GetContent<PortItem>())
        {
            bool furnishing = item is PortBedItem or PortBenchItem or PortBookcaseItem or PortChairItem
                or PortCounterItem or PortCrateItem or PortDraftingTableItem or PortFlowerBoxItem or PortInnSignItem
                or PortKegRackItem or PortLumberRackItem or PortMarketStallItem or PortNoticeBoardItem or PortOvenItem
                or PortPlotSign or PortRopeCoilItem or PortShadowArchItem or PortShipWheelItem or PortTableItem
                or PortTelescopeItem;
            (furnishing ? furniture : materials).Add(Stock(item));
        }
        materials.Register();
        furniture.Register();
    }
}
