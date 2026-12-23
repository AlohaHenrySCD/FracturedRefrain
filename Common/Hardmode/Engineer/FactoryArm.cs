using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Engineer;

public abstract class FactoryArm : EngineerPart
{
    internal abstract int Side { get; }
    internal bool BelongsTo(ChiefEngineer boss) => NPC.ai[0] == boss.NPC.whoAmI && NPC.ai[1] == boss.Encounter;
    private ChiefEngineer Parent => ChiefEngineer.Resolve((int)NPC.ai[0], (int)NPC.ai[1]);

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 78;
        NPC.lifeMax = 1300;
        NPC.defense = 22;
        NPC.knockBackResist = NPC.npcSlots = NPC.value = 0;
        NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void AI()
    {
        ChiefEngineer boss = Parent;
        if (boss == null)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) ChiefEngineer.Despawn(NPC);
            return;
        }
        NPC.timeLeft = 750;
        NPC.Center = boss.Socket(Side);
        NPC.velocity = Vector2.Zero;
        NPC.dontTakeDamage = !boss.Working(Side);
    }

    public override void OnKill() => Parent?.LoseArm(this);

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || Parent is not ChiefEngineer boss) return false;
        var texture = TextureAssets.Npc[Type].Value;
        var link = ModContent.Request<Texture2D>("FracturedRefrain/Common/Hardmode/Engineer/ArmLink",
            AssetRequestMode.ImmediateLoad).Value;
        int side = Side == ChiefEngineer.Rail ? -1 : 1;
        Vector2 shoulder = boss.NPC.Center + new Vector2(side * 62, 12);
        Vector2 span = NPC.Center - shoulder;
        int count = (int)System.Math.Ceiling(span.Length() / (link.Width - 2));
        float angle = span.ToRotation();
        Color tint = NPC.dontTakeDamage ? Color.Gray : Color.White;
        for (int i = 0; i < count; i++)
            spriteBatch.Draw(link, shoulder + span * ((i + .5f) / count) - screenPos, null,
                tint, angle, link.Size() / 2, 1f, 0, 0);
        spriteBatch.Draw(texture, NPC.Center - screenPos, null, tint, 0, texture.Size() / 2, 1f, 0, 0);
        return false;
    }
}

public sealed class RailArm : FactoryArm
{
    internal override int Side => ChiefEngineer.Rail;
}

public sealed class HammerArm : FactoryArm
{
    internal override int Side => ChiefEngineer.Hammer;
}
