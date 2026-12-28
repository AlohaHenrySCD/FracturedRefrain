using System.IO;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using FracturedRefrain.Content.NPCs.Town;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems;

public sealed class AzureLoongWorldSystem : ModSystem
{
    private const string Key = "AzureLoongFate";
    private const int ChoiceRange = 220;
    public static AzureLoongFate Fate { get; private set; }

    public override void ClearWorld() => Fate = AzureLoongFate.None;
    public override void SaveWorldData(TagCompound tag) => tag[Key] = (byte)Fate;
    public override void LoadWorldData(TagCompound tag) => Fate = (AzureLoongFate)tag.GetByte(Key);
    public override void NetSend(BinaryWriter writer) => writer.Write((byte)Fate);
    public override void NetReceive(BinaryReader reader) => Fate = (AzureLoongFate)reader.ReadByte();

    internal static bool CanFight(bool spar) => AzureLoongRules.CanFight(Fate, spar,
        ShatteredFirmamentSystem.InMainWorld, NPC.downedBoss2, Main.hardMode);

    internal static bool CanRecall => AzureLoongRules.CanRecall(Fate,
        ShatteredFirmamentSystem.InMainWorld, NPC.downedBoss2);

    internal static void MarkPending()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Fate != AzureLoongFate.None)
            return;
        Fate = AzureLoongFate.Pending;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static AzureLoong FindChoice(Player player)
    {
        if (!player.active || player.dead || player.ghost || !CanRecall)
            return null;
        foreach (NPC head in Main.ActiveNPCs)
            if (head.ModNPC is AzureLoong { Defeated: true, Landed: true } dragon && player.WithinRange(head.Center, ChoiceRange))
                return dragon;
        return null;
    }

    internal static void Choose(Player player, AzureLoongFate choice)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !AzureLoongRules.CanChoose(Fate, choice)
            || FindChoice(player) is not AzureLoong dragon)
            return;

        Fate = choice;
        string line = "Mods.FracturedRefrain.LoongStory." + (choice == AzureLoongFate.Slain ? "Farewell" : "Shelter");
        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.WorldData);
            ChatHelper.BroadcastChatMessage(NetworkText.FromKey(line), Color.Aquamarine);
        }
        else
            Main.NewText(Language.GetTextValue(line), Color.Aquamarine);

        if (choice == AzureLoongFate.Slain)
        {
            // A recalled head has no hit history. Always credit the player dealing the final blow.
            dragon.NPC.boss = true;
            dragon.NPC.friendly = dragon.NPC.dontTakeDamage = false;
            dragon.NPC.PlayerInteraction(player.whoAmI);
            dragon.NPC.StrikeInstantKill();
        }
        else
        {
            Main.BestiaryTracker.Kills.RegisterKill(dragon.NPC);
            dragon.BecomeTownNPC();
        }
    }

    internal static void Spar(Player player)
    {
        int type = ModContent.NPCType<AzureLoong>();
        if (Main.netMode == NetmodeID.MultiplayerClient || !CanFight(spar: true) || !player.active ||
            player.dead || player.ghost || NPC.AnyNPCs(type))
            return;

        foreach (NPC town in Main.ActiveNPCs)
        {
            if (town.ModNPC is not AzureLoongTownNPC || town.life <= 0 || !player.WithinRange(town.Center, 160))
                continue;

            Vector2 position = player.Center - new Vector2(0, 360);
            int index = NPC.NewNPC(town.GetSource_FromAI(), (int)position.X, (int)position.Y, type, Target: player.whoAmI);
            if (index < Main.maxNPCs && Main.npc[index].ModNPC is AzureLoong dragon)
                dragon.BeginSpar();
            return;
        }
    }
}
