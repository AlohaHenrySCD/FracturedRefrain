using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Items;

public abstract class SkyAiOrb : ModItem
{
    protected abstract Vector3 Glow { get; }

    public sealed override void SetStaticDefaults() => Item.ResearchUnlockCount = 3;

    public sealed override void SetDefaults()
    {
        Item.width = Item.height = 32;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.Red;
        Item.value = Item.sellPrice(gold: 1);
        Item.material = true;
    }

    public sealed override void PostUpdate()
    {
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(Item.Center, Glow);
    }
}
