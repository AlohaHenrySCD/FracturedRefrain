using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Buffs.SteelShudder;

internal sealed class FrostDrag : ModBuff
{
    public override string LocalizationCategory => "SteelShudder";
    public override void SetStaticDefaults() => Main.debuff[Type] = true;

    public override void Update(NPC npc, ref int buffIndex)
    {
        if (!npc.boss && !npc.friendly && npc.realLife < 0 && npc.knockBackResist > 0)
            npc.velocity.X *= .9f;
    }
}
