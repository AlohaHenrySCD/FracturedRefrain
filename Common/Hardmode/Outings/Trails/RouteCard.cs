using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Outings;

public sealed class RouteCard : Exhibit
{
    public override string Texture => $"FracturedRefrain/Common/Hardmode/Outings/Trails/{Name}";
    public override string LocalizationCategory => "Trails.Items";

    public override void AddRecipes() => CreateRecipe().AddIngredient(ItemID.Book).AddIngredient(ItemID.Cobweb, 3)
        .AddTile(TileID.WorkBenches).AddCondition(Condition.Hardmode).Register();

    public override bool AltFunctionUse(Player player) => true;

    public override bool? UseItem(Player player)
    {
        if (!Local(player)) return true;

        TrailRun run = TrailRoutes.LocalRun(player);
        if (player.altFunctionUse == 2)
        {
            if (player.controlDown && run != null)
                Expedition.Request(ExpeditionAction.Trail, 2, run.Revision, run.Route);
            else
                Expedition.Request(ExpeditionAction.Trail, 1);
        }
        else if (run == null)
            Expedition.Request(ExpeditionAction.Trail);
        else
        {
            int selected = Hover(run);
            if (selected >= 0)
                Expedition.Request(ExpeditionAction.Trail, (byte)(3 + selected), run.Revision, run.Route);
            else
                Expedition.Request(ExpeditionAction.Trail, 1);
        }
        return true;
    }

    internal static int Hover(TrailRun run)
    {
        int selected = -1;
        float best = 26 * 26;
        for (int i = 0; i < run.Count; i++)
        {
            float distance = Vector2.DistanceSquared(Main.MouseWorld, run.Position(i));
            if (distance >= best) continue;
            selected = i;
            best = distance;
        }
        return selected;
    }
}
