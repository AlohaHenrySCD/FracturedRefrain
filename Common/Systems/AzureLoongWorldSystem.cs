using System.IO;
using FracturedRefrain.Content.NPCs.Bosses.AzureLoong;
using FracturedRefrain.Content.NPCs.Town;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems;

public enum AzureLoongFate : byte { None = 0, Slain = 1, Spared = 2 }

public sealed class AzureLoongWorldSystem : ModSystem
{
    private const string Key = "AzureLoongFate";
    internal const int ChoiceRange = 220;
    public static AzureLoongFate Fate { get; private set; }

    public override void ClearWorld() => Fate = AzureLoongFate.None;
    public override void SaveWorldData(TagCompound tag) => tag[Key] = (byte)Fate;
    public override void LoadWorldData(TagCompound tag) => Fate = (AzureLoongFate)tag.GetByte(Key);
    public override void NetSend(BinaryWriter writer) => writer.Write((byte)Fate);
    public override void NetReceive(BinaryReader reader) => Fate = (AzureLoongFate)reader.ReadByte();

    internal static void Choose(Player player, AzureLoongFate choice)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead ||
            Fate != AzureLoongFate.None || choice is not (AzureLoongFate.Slain or AzureLoongFate.Spared))
            return;

        foreach (NPC head in Main.ActiveNPCs)
        {
            if (head.ModNPC is not AzureLoong { Defeated: true } dragon || !player.WithinRange(head.Center, ChoiceRange))
                continue;

            Fate = choice;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);

            if (choice == AzureLoongFate.Slain)
            {
                head.dontTakeDamage = false;
                head.StrikeInstantKill();
            }
            else
                dragon.Dissolve();
            return;
        }
    }

    internal static void Spar(Player player)
    {
        int type = ModContent.NPCType<AzureLoong>();
        if (Main.netMode == NetmodeID.MultiplayerClient || !player.active || player.dead ||
            Fate != AzureLoongFate.Spared || NPC.AnyNPCs(type))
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
