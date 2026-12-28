using System.IO;
using FracturedRefrain.Common.Configs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.VanillaBosses;

internal static class VanillaBossSystem
{
    internal static bool IsEnabled => BossRules.Enabled(
        ModContent.GetInstance<FracturedRefrainServerConfig>().EnableVanillaBossRework,
        ModLoader.HasMod("CalamityMod"), ModLoader.HasMod("FargowiltasSouls"));
}

public abstract class VanillaBossController : GlobalNPC
{
    protected abstract bool Matches(int type);
    protected abstract int BaseLife { get; }
    protected virtual int? BaseDefense => null;
    protected ushort Timer;
    protected byte Step;

    public sealed override bool InstancePerEntity => true;
    public sealed override bool AppliesToEntity(NPC entity, bool lateInstantiation) =>
        Matches(entity.type) && VanillaBossSystem.IsEnabled;

    public sealed override void SetDefaults(NPC npc)
    {
        npc.lifeMax = BaseLife;
        if (BaseDefense is int defense)
            npc.defense = defense;
    }

    public sealed override void PostAI(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !npc.active || npc.life <= 0 ||
            !npc.HasValidTarget || !npc.HasPlayerTarget || !VanillaBossSystem.IsEnabled)
            return;

        byte previous = Step;
        Tick(npc, Main.player[npc.target]);
        if (previous != Step)
            npc.netUpdate = true;
    }

    protected abstract void Tick(NPC npc, Player target);

    public sealed override void SendExtraAI(NPC npc, BitWriter bits, BinaryWriter writer)
    {
        writer.Write(Timer);
        writer.Write(Step);
    }

    public sealed override void ReceiveExtraAI(NPC npc, BitReader bits, BinaryReader reader)
    {
        Timer = reader.ReadUInt16();
        Step = reader.ReadByte();
    }

    protected static void Fire<T>(NPC npc, Vector2 from, Vector2 velocity, float parameter = 0)
        where T : BossShot => BossShot.Spawn<T>(npc, from, velocity, parameter);
}
