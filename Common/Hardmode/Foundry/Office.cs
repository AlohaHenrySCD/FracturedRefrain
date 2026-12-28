using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static FracturedRefrain.Common.Hardmode.Expedition;

namespace FracturedRefrain.Common.Hardmode.Foundry;

public sealed partial class Workshop
{
    private static void InspectOffice(Player player, StationKind kind)
    {
        if (!Main.hardMode) { Tell(player, "Dust"); return; }
        if (kind == StationKind.Secret)
        {
            if (!NPC.downedMechBoss1 || !NPC.downedMechBoss2 || !NPC.downedMechBoss3 ||
                !Has(Record.Engineer) || player.HeldItem.ModItem is not SurveyLens)
            {
                Tell(player, "Unreadable");
                return;
            }
            if (!Has(Record.Order))
            {
                Mark(Record.Order);
                Give<BrokenNeedle>(player);
            }
            Tell(player, "SeventhOrder");
            Tell(player, "Thread");
            return;
        }

        if (Carries<EmployeeBadge>(player))
        {
            if (!Has(Record.Doll))
            {
                Mark(Record.Doll);
                Tell(player, "DollNote");
            }
            if (!Has(Record.Patrol))
            {
                Mark(Record.Patrol);
                Give<PatrolReport>(player);
            }
            Tell(player, "GuardNote");
            Tell(player, "GuardCopy");
            return;
        }
        Mark(Record.Doll);
        Tell(player, "DollNote");
        Tell(player, Has(Record.Engineer) ? "ReturnToPlant" : "Cabinet");
    }
}

public sealed class PatrolReport : Exhibit
{
    public override void SetStaticDefaults() =>
        ItemID.Sets.ShimmerTransformToItem[Type] = ModContent.ItemType<ParkRoster>();
    public override void AddRecipes() => Copy(Record.Patrol).Register();
    public override bool? UseItem(Player player)
    {
        if (Local(player)) Tell(player, "GuardNote");
        return true;
    }
}

public sealed class ParkRoster : Exhibit
{
    public override bool? UseItem(Player player)
    {
        if (Local(player)) Tell(player, "Roster");
        return true;
    }
}

public sealed class BrokenNeedle : Exhibit
{
    public override void SetStaticDefaults() =>
        ItemID.Sets.ShimmerTransformToItem[Type] = ModContent.ItemType<OldNeedle>();
    public override void AddRecipes() => Copy(Record.Order).AddRecipeGroup(RecipeGroupID.IronBar).Register();
    public override bool? UseItem(Player player)
    {
        if (Local(player)) Tell(player, "Thread");
        return true;
    }
}

public sealed class OldNeedle : Exhibit
{
    public override bool? UseItem(Player player)
    {
        if (Local(player)) Request(ExpeditionAction.Register);
        return true;
    }
}
