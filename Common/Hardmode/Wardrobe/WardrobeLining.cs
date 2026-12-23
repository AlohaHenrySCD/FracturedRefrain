using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Wardrobe;

public sealed partial class WardrobePlayer
{
    public override void TransformDrawData(ref PlayerDrawSet drawInfo)
    {
        if (Main.netMode == NetmodeID.Server || drawInfo.headOnlyRender)
            return;

        // Match the visible slots after vanity, transformations and other overrides.
        if (EquipLoader.GetEquipTexture(EquipType.Body, Player.body)?.Item is WardrobeArmor)
        {
            Main.instance.LoadArmorBody(ArmorIDs.Body.SilverChainmail);
            AddLining(ref drawInfo, TextureAssets.ArmorBodyComposite[Player.body],
                TextureAssets.ArmorBodyComposite[ArmorIDs.Body.SilverChainmail]);
        }
        if (EquipLoader.GetEquipTexture(EquipType.Legs, Player.legs)?.Item is WardrobeArmor)
        {
            Main.instance.LoadArmorLegs(ArmorIDs.Legs.SilverGreaves);
            AddLining(ref drawInfo, TextureAssets.ArmorLeg[Player.legs],
                TextureAssets.ArmorLeg[ArmorIDs.Legs.SilverGreaves]);
        }
    }

    // Reuse the exact source rectangle, rotation and dye of each composite arm,
    // shoulder, torso or leg slice, including the game's segmented sitting pose.
    private static void AddLining(ref PlayerDrawSet drawInfo, Asset<Texture2D> armor, Asset<Texture2D> lining)
    {
        // Pending loads can share the same temporary texture with other layers.
        if (!armor.IsLoaded || !lining.IsLoaded)
            return;

        var layers = drawInfo.DrawDataCache;
        for (int i = layers.Count - 1; i >= 0; i--)
        {
            DrawData layer = layers[i];
            if (layer.texture != armor.Value)
                continue;

            layer.texture = lining.Value;
            layer.color = layer.color.MultiplyRGB(new Color(105, 112, 132));
            layers.Insert(i, layer);
            if (i < drawInfo.projectileDrawPosition)
                drawInfo.projectileDrawPosition++;
        }
    }
}
