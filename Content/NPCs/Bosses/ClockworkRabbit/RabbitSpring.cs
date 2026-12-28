using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.ClockworkRabbit;

// Use vanilla NPC strikes so melee swings and player projectiles share one server-side latch.
public sealed class RabbitSpring : ModNPC
{
    public override string LocalizationCategory => "ClockworkRabbit.NPCs";

    private ClockworkRabbitBoss Owner
    {
        get
        {
            int index = (int)NPC.ai[0];
            if ((uint)index < Main.maxNPCs && Main.npc[index] is { active: true, ModNPC: ClockworkRabbitBoss boss } owner &&
                owner.ai[3] == NPC.ai[1] && boss.Chasing)
                return boss;
            return null;
        }
    }

    public override void SetStaticDefaults()
    {
        NPCID.Sets.NPCBestiaryDrawOffset.Add(Type, new NPCID.Sets.NPCBestiaryDrawModifiers { Hide = true });
        NPCID.Sets.ImmuneToAllBuffs[Type] = true;
        if (Main.netMode != NetmodeID.Server && !Main.dedServ)
            NPCID.Sets.TrailingMode[Type] = 3; // Client positions and rotations, one per tick.
    }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 38;
        NPC.lifeMax = 1;
        NPC.aiStyle = -1;
        NPC.trapImmune = NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.knockBackResist = 0;
        NPC.dontCountMe = true;
    }

    public override bool CheckActive() => false;
    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;
    public override bool? CanBeHitByItem(Player player, Item item) => Owner?.SpringExposed == true ? null : false;
    public override bool? CanBeHitByProjectile(Projectile p) =>
        Owner?.SpringExposed == true && p.friendly && !p.hostile && (uint)p.owner < Main.maxPlayers && Main.player[p.owner].active && !p.minion && !p.sentry &&
        !ProjectileID.Sets.MinionShot[p.type] && !ProjectileID.Sets.SentryShot[p.type] ? null : false;

    public override bool CheckDead()
    {
        NPC.life = 1;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Owner?.Deflect(NPC.Center);
        return false;
    }

    internal void Remove()
    {
        NPC.active = false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
    }

    public override void AI()
    {
        if (Owner is not { } boss)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Remove();
            return;
        }
        NPC.Center = boss.SpringPosition;
        if (Main.netMode != NetmodeID.Server)
        {
            NPC.scale = 1.5f;
            NPC.rotation += 0.23f;
            Lighting.AddLight(NPC.Center, 1f, 0.65f, 0.15f);
        }
    }

    // The always-drawn owner paints the key above its coat regardless of NPC slot order.
    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor) => false;
}
