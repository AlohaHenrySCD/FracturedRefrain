using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
        NPC.lifeMax = 1800;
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
        var link = ChiefEngineer.PartTexture("ArmLink");
        var wheel = ChiefEngineer.PartTexture("Flywheel");
        int side = Side == ChiefEngineer.Rail ? -1 : 1;
        Vector2 shoulder = boss.NPC.Center - screenPos + new Vector2(side * 62, 0);
        Vector2 wrist = NPC.Center - screenPos - new Vector2(0, 20);
        Vector2 elbow = Vector2.Lerp(shoulder, wrist, .56f) - new Vector2(0, 33);
        Color tint = NPC.dontTakeDamage ? Color.Gray : Color.White;
        Piston(shoulder, elbow);
        Piston(elbow, wrist);
        spriteBatch.Draw(wheel, shoulder, null, tint, (elbow - shoulder).ToRotation(), wheel.Size() / 2, .26f, 0, 0);
        spriteBatch.Draw(wheel, elbow, null, tint, side * boss.WheelAngle, wheel.Size() / 2, .34f, 0, 0);
        spriteBatch.Draw(texture, NPC.Center - screenPos, null, tint, 0, texture.Size() / 2, 1f, 0, 0);
        float charge = boss.ArmCharge(Side);
        if (charge > 0) DrawCharge(shoulder, elbow, wrist, charge);
        return false;

        void Piston(Vector2 start, Vector2 end)
        {
            Vector2 span = end - start;
            spriteBatch.Draw(link, (start + end) * .5f, null, tint, span.ToRotation(), link.Size() / 2,
                new Vector2(span.Length() / link.Width, 1f), SpriteEffects.None, 0);
        }
    }

    private void DrawCharge(Vector2 shoulder, Vector2 elbow, Vector2 wrist, float charge)
    {
        bool rail = Side == ChiefEngineer.Rail;
        Color color = rail ? Color.Cyan : Color.OrangeRed;
        for (int i = 0; i < 3; i++)
        {
            float head = (charge * 2 + i / 3f) % 1f;
            Vector2 pulse = AlongArm(head);
            EngineerFX.Line(AlongArm(System.Math.Max(0, head - .09f)), pulse, 3, color);
            EngineerFX.Glow(pulse, 16, color * .8f);
        }

        Vector2 hub = wrist + new Vector2(0, rail ? 26 : 34);
        EngineerFX.Glow(hub, 28 + 25 * charge, color * (.4f + .6f * charge));
        EngineerFX.Star(hub, 36 * charge, Color.White * charge);
        if (rail)
        {
            Vector2 point = hub + new Vector2(-15, 27);
            for (int i = 1; i <= 6; i++)
            {
                float jump = i == 6 ? 0 : 5 * System.MathF.Sin(i * 11 + charge * 50);
                Vector2 next = hub + new Vector2(i * 5 - 15, 27 + jump);
                EngineerFX.Line(point, next, 2, Color.LightCyan * charge);
                point = next;
            }
        }
        else
        {
            Vector2 edge = hub + new Vector2(0, 22);
            EngineerFX.Line(edge - Vector2.UnitX * 30, edge + Vector2.UnitX * 30, 3, Color.Gold * charge);
        }

        Vector2 AlongArm(float t) => t < .5f
            ? Vector2.Lerp(shoulder, elbow, t * 2)
            : Vector2.Lerp(elbow, wrist, t * 2 - 1);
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
