using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode;

public abstract class WorkshopMaterial : ModItem
{
    public override void SetDefaults()
    {
        Item.width = Item.height = 22;
        Item.maxStack = Item.CommonMaxStack;
        Item.rare = ItemRarityID.Pink;
        Item.value = Item.sellPrice(silver: 2);
    }
}

public sealed class DeepPearl : WorkshopMaterial { }

public sealed class TideSilk : WorkshopMaterial { }

public sealed class ServicePart : WorkshopMaterial { }

public sealed class OverloadCore : WorkshopMaterial { }

public sealed class DriveShaft : WorkshopMaterial { }

public sealed class OriginalInk : WorkshopMaterial { }

public sealed class LooseCover : WorkshopMaterial { }

public sealed class FilmScrap : WorkshopMaterial { }

public sealed class HarvestWax : WorkshopMaterial { }

public sealed class FrostGear : WorkshopMaterial { }

public sealed class EmberAsh : WorkshopMaterial { }

public sealed class KilnGlass : WorkshopMaterial
{
    public override void AddRecipes() => CreateRecipe(3)
        .AddIngredient(ItemID.Glass, 3).AddIngredient(ItemID.HellstoneBar)
        .AddIngredient<EmberAsh>(2).AddTile(TileID.Hellforge).Register();
}

public sealed class DemonIchor : WorkshopMaterial { }

public sealed class LivingMagma : WorkshopMaterial { }

public sealed class InfernalSteel : WorkshopMaterial
{
    public override void AddRecipes()
    {
        foreach (int bar in new[] { ItemID.TitaniumBar, ItemID.AdamantiteBar })
            CreateRecipe(3).AddIngredient(bar).AddIngredient(ItemID.HellstoneBar, 2)
                .AddIngredient<LivingMagma>().AddTile(TileID.Hellforge)
                .AddCondition(Condition.DownedMechBossAny).Register();
    }
}
