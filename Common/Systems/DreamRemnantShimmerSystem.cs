using FracturedRefrain.Common.Hardmode.CrimsonTailor;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Items.Weapons;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class DreamRemnantShimmerSystem : ModSystem
{
    private int remnantType, shardType;

    public override void PostSetupContent()
    {
        remnantType = ModContent.ItemType<DreamRemnant>();
        shardType = ModContent.ItemType<CrimsonThreadShard>();
    }

    public override void PreUpdateItems()
    {
        // Vanilla commits on the server. Clients need the same mapping for CanShimmer.
        bool ready = ShatteredFirmamentSystem.InMainWorld && NPC.downedMoonlord && InvestigationWorldSystem.CanReachTrueEnding;
        ItemID.Sets.ShimmerTransformToItem[remnantType] = ready ? ModContent.ItemType<StitchedStarlightValise>() : -1;
        ItemID.Sets.ShimmerTransformToItem[shardType] = ready ? ModContent.ItemType<DawnweaversShears>() : -1;
    }

    public override void OnWorldUnload() => ResetTransform();
    public override void ClearWorld() => ResetTransform();
    public override void Unload() => ResetTransform();

    private void ResetTransform()
    {
        if (remnantType > 0 && remnantType < ItemID.Sets.ShimmerTransformToItem.Length)
            ItemID.Sets.ShimmerTransformToItem[remnantType] = -1;
        if (shardType > 0 && shardType < ItemID.Sets.ShimmerTransformToItem.Length)
            ItemID.Sets.ShimmerTransformToItem[shardType] = -1;
    }
}
