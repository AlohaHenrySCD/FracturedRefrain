using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.GameContent;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Players;

public sealed class BlankNotebookPlayer : ModPlayer
{
    internal bool Faded;
    internal bool Overdue;

    public override void ResetEffects()
    {
        Faded = false;
        Overdue = false;
    }

    public override void PostUpdateEquips()
    {
        if (!Faded)
            return;
        Player.statDefense -= 25;
        Player.endurance -= .1f;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (!Overdue)
            return;
        Player.moveSpeed *= 0.7f;
        Player.maxRunSpeed *= 0.7f;
        Player.accRunSpeed *= 0.7f;
    }

    public override void TransformDrawData(ref PlayerDrawSet drawInfo)
    {
        if (!Faded || Main.netMode == NetmodeID.Server || drawInfo.shadow != 0)
            return;
        var layers = drawInfo.DrawDataCache;
        for (int i = 0; i < layers.Count; i++)
        {
            DrawData layer = layers[i];
            layer.color = Color.Lerp(layer.color, new Color(243, 238, 219, layer.color.A), .55f) * .53f;
            layers[i] = layer;
        }

        // Broken graphite contours along the silhouette, separate from equipment dyes.
        for (int side = -1; side <= 1; side += 2)
            for (int n = 0; n < 4; n++)
            {
                Vector2 offset = new(side * (Player.width / 2 + n % 2), n * 11 - 20);
                layers.Add(new DrawData(TextureAssets.MagicPixel.Value, Player.Center - Main.screenPosition + offset,
                    new Rectangle(0, 0, 1, 1), new Color(204, 197, 179, 180), side * .15f,
                    Vector2.Zero, new Vector2(1.5f, 7), SpriteEffects.None));
            }
    }
}
