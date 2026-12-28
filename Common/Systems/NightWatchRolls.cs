using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

// Only the local player's attacks write and consume marks. NPC instances isolate slot reuse.
public sealed class NightWatchMark : GlobalNPC
{
    public override bool InstancePerEntity => true;
    private uint lastHit;
    private bool marked;
    internal bool Active => marked && unchecked(Main.GameUpdateCount - lastHit) < 180;

    internal void Refresh()
    {
        marked = true;
        lastHit = Main.GameUpdateCount;
    }
}

// One server roll seed per world session. Rejoining never rerolls a living companion.
public sealed class NightWatchRolls : ModSystem
{
    internal static uint Seed { get; private set; }

    public override void OnWorldLoad()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Seed = (uint)Main.rand.Next();
    }

    public override void NetSend(BinaryWriter writer) => writer.Write(Seed);
    public override void NetReceive(BinaryReader reader) => Seed = reader.ReadUInt32();
}
