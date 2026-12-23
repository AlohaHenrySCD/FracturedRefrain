using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Items.Weapons;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class DreamRemnantShimmerSystem : ModSystem
{
    private int remnantType;

    public override void PostSetupContent() => remnantType = ModContent.ItemType<DreamRemnant>();

    public override void PreUpdateItems()
    {
        // Clients need CanShimmer for presentation. Vanilla only commits the conversion
        // in single-player or on the server, using the destination on that tick.
        int result = -1;
        if (ShatteredFirmamentSystem.InMainWorld && NPC.downedMoonlord && InvestigationWorldSystem.CanReachTrueEnding)
            result = Main.dayTime ? ModContent.ItemType<DawnweaversShears>() : ModContent.ItemType<StitchedStarlightValise>();

        ItemID.Sets.ShimmerTransformToItem[remnantType] = result;
    }

    public override void OnWorldUnload() => ResetTransform();
    public override void ClearWorld() => ResetTransform();
    public override void Unload() => ResetTransform();

    private void ResetTransform()
    {
        if (remnantType > 0 && remnantType < ItemID.Sets.ShimmerTransformToItem.Length)
            ItemID.Sets.ShimmerTransformToItem[remnantType] = -1;
    }
}
