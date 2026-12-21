using FracturedRefrain.Content.NPCs;
using System.IO;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems;

public sealed class FerTownRespawnSystem : ModSystem
{
    public static bool UnlockedFerSpawn;

    public override void ClearWorld()
    {
        UnlockedFerSpawn = false;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        tag[nameof(UnlockedFerSpawn)] = UnlockedFerSpawn;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        UnlockedFerSpawn = tag.GetBool(nameof(UnlockedFerSpawn));
        UnlockedFerSpawn |= NPC.AnyNPCs(ModContent.NPCType<Fer>());
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.WriteFlags(UnlockedFerSpawn);
    }

    public override void NetReceive(BinaryReader reader)
    {
        reader.ReadFlags(out UnlockedFerSpawn);
    }
}
