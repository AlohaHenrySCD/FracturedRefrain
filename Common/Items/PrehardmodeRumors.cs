using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.Items.Vanity;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Items;

// Leave the Guide and the world investigation alone. Even in a shared world,
// a rider's own ticket determines whether to suggest a trip or a replay.
public sealed class PrehardmodeRumors : GlobalItem
{
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Main.netMode == NetmodeID.Server || Main.gameMenu || !ShatteredFirmamentSystem.InMainWorld)
            return;

        string key = item.type switch
        {
            ItemID.EaterOfWorldsBossBag or ItemID.BrainOfCthulhuBossBag or
                ItemID.DemoniteBar or ItemID.CrimtaneBar when NPC.downedBoss2 && !Main.hardMode => "Workshop",
            ItemID.ShadowScale or ItemID.TissueSample when NPC.downedBoss2 && !Main.hardMode => RideHint(),
            ItemID.MinecartTrack when NPC.downedBoss2 => RideHint(),
            // Client-side sections may be unloaded. State the fallback condition
            // instead of trying to duplicate the server's bookshelf scan.
            ItemID.Book => GrandLibraryWorldSystem.HasLibrary ? "Bookshelf" : "LooseBook",
            ItemID.SkeletronBossBag when NPC.downedBoss3 && !Main.hardMode => "Descent",
            ItemID.GoldenKey when NPC.downedBoss3 => "Dungeon",
            ItemID.GuideVoodooDoll when NPC.downedBoss3 && !Main.hardMode => "Bridge",
            _ => item.ModItem switch
            {
                RabbitWindingKey when NPC.downedBoss3 && !Main.hardMode => "Footprints",
                StoppedPocketWatch => "Watch",
                FilledSilverJug when GrandLibraryWorldSystem.HasLibrary => "ReturnWater",
                _ => null
            }
        };
        if (key != null)
            tooltips.Add(new TooltipLine(Mod, "PrehardmodeRumor",
                Language.GetTextValue("Mods.FracturedRefrain.PrehardmodeRumors." + key)));
    }

    private static string RideHint()
    {
        var rider = Main.LocalPlayer.GetModPlayer<MidnightTrainPlayer>();
        return rider.Unread ? null : rider.HasTicket ? "Replay" : "NightRide";
    }
}
