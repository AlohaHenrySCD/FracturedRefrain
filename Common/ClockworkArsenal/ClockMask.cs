using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Items.Armor;

public abstract class ClockMask : ModItem
{
    public override bool IsArmorSet(Item head, Item body, Item legs) =>
        body.type == ModContent.ItemType<ClockCoat>() && legs.type == ModContent.ItemType<ClockGreaves>();

    public override void UpdateArmorSet(Player player)
    {
        player.setBonus = Terraria.Localization.Language.GetTextValue("Mods.FracturedRefrain.ClockworkArsenal.Beat");
        int phase = (int)(Main.time % 240);
        if (phase < 60)
        {
            player.GetDamage(DamageClass.Generic) += .12f;
            if (Main.netMode != NetmodeID.Server && phase % 5 == 0)
            {
                var direction = (phase * Microsoft.Xna.Framework.MathHelper.TwoPi / 60).ToRotationVector2();
                Dust.NewDustPerfect(player.Center + direction * 26, DustID.GoldFlame, direction).noGravity = true;
            }
        }
    }
}
