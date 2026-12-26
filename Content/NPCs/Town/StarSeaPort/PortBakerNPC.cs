using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town.StarSeaPort;

[AutoloadHead]
public sealed class PortBakerNPC : PortResident
{
    public override void AddShops() => new NPCShop(Type)
        .Add(Stock<PortCounterItem>())
        .Add(Stock<PortOvenItem>())
        .Add(Stock<PortKegRackItem>())
        .Add(Stock<PortInnSignItem>())
        .Add(Stock<PortTableItem>())
        .Add(Stock<PortChairItem>())
        .Add(Stock<PortFlowerBoxItem>())
        .Add(ItemID.Teacup)
        .Add(ItemID.ApplePie)
        .Add(ItemID.Ale)
        .Add(ItemID.CoffeeCup)
        .Register();
}
