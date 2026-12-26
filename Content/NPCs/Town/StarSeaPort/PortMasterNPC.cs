using FracturedRefrain.Common.StarSeaPort;
using FracturedRefrain.Content.Items.Placeable.StarSeaPort;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Town.StarSeaPort;

[AutoloadHead]
public sealed class PortMasterNPC : PortResident
{
    public override void AddShops() => new NPCShop(Type)
        .Add(Stock<PortPlotSign>())
        .Add(Stock<PortBannerItem>())
        .Add(Stock<PortNoticeBoardItem>())
        .Add(Stock<PortBenchItem>())
        .Add(Stock<PortStreetLampItem>())
        .Add(Stock<PortHarborLanternItem>())
        .Add(Stock<PortBalustradeWallItem>())
        .Register();

    public override string GetChat()
    {
        PortServices.ResetQuote();
        if (PortTown.Upset)
            return Text("NPCs.PortMasterNPC.ChatUpset");
        return PortTown.Missing > 0 ? Text(PortTown.Missing <= 3 ? "Minor" : "Damage", PortTown.Missing) : base.GetChat();
    }

    public override void SetChatButtons(ref string button, ref string button2)
    {
        base.SetChatButtons(ref button, ref button2);
        button2 = Text(PortServices.Quoted ? "Confirm" : "Inspect");
    }

    public override void OnChatButtonClicked(bool firstButton, ref string shop)
    {
        base.OnChatButtonClicked(firstButton, ref shop);
        if (firstButton)
            PortServices.ResetQuote();
        else
            PortServices.Request(PortServices.Quoted ? PortServices.Action.Repair : PortServices.Action.Inspect);
    }

    public override void ModifyActiveShop(string shopName, Item[] items)
    {
        if (PortTown.Upset)
            foreach (Item item in items)
                if (item?.ModItem is PortItem && item.shopCustomPrice is int price)
                    item.shopCustomPrice = price + System.Math.Max(1, price / 20);
    }
}
