using System.Collections.Generic;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.AzureLoong;

public sealed class LoongThunderNode : ModNPC
{
    private const int Flight = 38, WarnTicks = 44, PulseTicks = 12;
    private int Age => (int)NPC.ai[1];
    private bool Charged => NPC.ai[2] != 0;
    private int Period => Charged ? 96 : 126;
    private float PulseRadius => Charged ? 128f : 110f;
    private int Cycle => (Age - Flight) % Period;
    private bool Warning => Age >= Flight && Cycle >= Period - WarnTicks;
    private bool Pulse => Age >= Flight + Period && Cycle < PulseTicks;
    private float WarnProgress => Warning ? (Cycle - (Period - WarnTicks)) / (float)WarnTicks : 0;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = NPC.height = 36;
        NPC.lifeMax = 110;
        NPC.defense = NPC.damage = 0;
        NPC.knockBackResist = NPC.npcSlots = NPC.value = 0;
        NPC.noGravity = NPC.noTileCollide = NPC.netAlways = true;
        NPC.aiStyle = -1;
        NPC.HitSound = SoundID.NPCHit5;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        // Keep thunder nodes crisp to pop in Master / Legendary (~180 / ~240 HP).
        NPC.lifeMax = (int)(NPC.lifeMax * 0.55f * balance);
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        NPC head = Main.npc[(int)NPC.ai[0]];
        NPC.ai[1]++;
        if (!head.active || head.ModNPC is not AzureLoong { Fighting: true })
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                NPC.active = false;
                NPC.netUpdate = true;
            }
            return;
        }
        if (Charged && NPC.width == 36)
        {
            Vector2 center = NPC.Center;
            NPC.width = NPC.height = 42;
            NPC.Center = center;
        }
        if (Age < Flight)
            NPC.velocity *= (Flight - Age) / (float)(Flight - Age + 1);
        else
            NPC.velocity = Vector2.Zero;
        if (Age == Flight && Main.netMode != NetmodeID.MultiplayerClient)
        {
            NPC.netUpdate = true;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Vector2.Zero,
                ModContent.ProjectileType<LoongThunderOrb>(), Charged ? 11 : 13, 0, Main.myPlayer, NPC.whoAmI);
        }
        if (Main.netMode != NetmodeID.Server)
            Lighting.AddLight(NPC.Center, Warning ? Vector3.One : new Vector3(0.1f, 0.5f, 0.7f));
    }

    // Each pair belongs to the lower slot. Rendering and collision use the same endpoints.
    private IEnumerable<(Vector2 End, bool Live)> Rays()
    {
        if (Age < Flight)
            yield break;
        for (int slot = NPC.whoAmI + 1; slot < Main.maxNPCs; slot++)
        {
            NPC other = Main.npc[slot];
            if (other.active && other.ModNPC is LoongThunderNode node &&
                other.ai[0] == NPC.ai[0] && node.Age >= Flight && NPC.DistanceSQ(other.Center) < 420 * 420)
                yield return (other.Center, true);
        }
    }

    internal bool Hits(Rectangle box)
    {
        float point = 0;
        foreach (var ray in Rays())
            if (ray.Live && Collision.CheckAABBvLineCollision(box.TopLeft(), box.Size(), NPC.Center,
                ray.End, Charged ? 14 : 12, ref point))
                return true;
        if (Pulse && box.ClosestPointInRect(NPC.Center).DistanceSQ(NPC.Center) <= PulseRadius * PulseRadius)
            return true;
        return false;
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;

        void DrawSegment(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 d = b - a;
            batch.Draw(TextureAssets.MagicPixel.Value, a - screenPos, new Rectangle(0, 0, 1, 1),
                color, d.ToRotation(), new Vector2(0, 0.5f), new Vector2(d.Length() + 1, width), SpriteEffects.None, 0);
        }

        // Draw web arcs between nearby thunder nodes.
        foreach (var ray in Rays())
        {
            Vector2 last = NPC.Center;
            int steps = 1 + (int)(NPC.Distance(ray.End) / 18);
            for (int i = 1; i <= steps; i++)
            {
                Vector2 next = Vector2.Lerp(NPC.Center, ray.End, i / (float)steps);
                if (i < steps)
                    next += (i * 2.4f + Age / 3).ToRotationVector2() * 5;
                DrawSegment(last, next, 9, Color.DeepSkyBlue * 0.55f);
                DrawSegment(last, next, 3, Color.LightCyan);
                last = next;
            }
        }

        // Draw circular telegraphed pulse ring instead of cross rays.
        if (Warning || Pulse)
        {
            const int ringSteps = 22;
            float r = Pulse ? PulseRadius : PulseRadius * (1.28f - 0.28f * WarnProgress);
            Vector2 RingPt(int k, float rad, float jitter)
            {
                float a = MathHelper.TwoPi * k / ringSteps;
                float j = jitter > 0 ? ((k * 3.1f + Age * 0.5f).ToRotationVector2().X * jitter) : 0;
                return NPC.Center + a.ToRotationVector2() * (rad + j);
            }
            if (Warning)
            {
                // Outer boundary preview ring + contracting charge ring.
                for (int k = 0; k < ringSteps; k++)
                {
                    DrawSegment(RingPt(k, PulseRadius, 0), RingPt(k + 1, PulseRadius, 0),
                        2, Color.Cyan * (0.28f + 0.45f * WarnProgress));
                    DrawSegment(RingPt(k, r, 0), RingPt(k + 1, r, 0),
                        2, Color.Gold * (0.35f + 0.5f * WarnProgress));
                }
            }
            else
            {
                float fade = 1f - Cycle / (float)PulseTicks;
                for (int k = 0; k < ringSteps; k++)
                {
                    Vector2 a = RingPt(k, PulseRadius, 7);
                    Vector2 b = RingPt(k + 1, PulseRadius, 7);
                    DrawSegment(a, b, 11 * fade, Color.DeepSkyBlue * (0.65f * fade));
                    DrawSegment(a, b, 4 * fade, Color.LightCyan * fade);
                }
            }
        }
        Texture2D tex = TextureAssets.Npc[Type].Value;
        float size = Charged ? 1.18f : 1;
        if (Warning)
            batch.Draw(tex, NPC.Center - screenPos, null, new Color(190, 210, 130, 0), -Age * 0.1f,
                tex.Size() / 2, size * 1.45f, SpriteEffects.None, 0);
        batch.Draw(tex, NPC.Center - screenPos, null, Color.White, Age * 0.08f,
            tex.Size() / 2, size, SpriteEffects.None, 0);
        return false;
    }
}
