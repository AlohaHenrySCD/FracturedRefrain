using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town.StarSeaPort;

[AutoloadHead]
public sealed class PortNavigatorNPC : PortResident
{
    public override void AddShops() => new NPCShop(Type)
        .Add(Stock<PortTelescopeItem>())
        .Add(Stock<PortStarBeaconTileItem>())
        .Add(Stock<PortBronzeGiltBlockItem>())
        .Add(Stock<PortBronzeDomeWallItem>())
        .Add(Stock<PortBookcaseItem>())
        .Add(Stock<PortFlowerBoxItem>())
        .Register();
}
