using FracturedRefrain.Common.Systems;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using static System.MathF;

namespace FracturedRefrain.Content.NPCs.Bosses.AzureLoong;

public sealed partial class AzureLoong
{
    private static readonly Color Frost = new(96, 219, 255, 0);
    private static readonly Color Amber = new(255, 181, 73, 0);
    private static Asset<Texture2D> scales, giltScales, plume, leg, talon, mist, diveHead, roarHead, glowMask, thunderOrb;

    private void LoadArtwork()
    {
        Asset<Texture2D> Art(string suffix) => ModContent.Request<Texture2D>(Texture + suffix);
        scales = Art("Body");
        giltScales = Art("BodyGold");
        plume = Art("Tail");
        leg = Art("Limb");
        talon = Art("Claw");
        mist = Art("Cloud");
        diveHead = Art("Fierce");
        roarHead = Art("Roar");
        glowMask = Art("_Glow");
        thunderOrb = ModContent.Request<Texture2D>(ModContent.GetInstance<LoongThunderNode>().Texture);
    }

    public override void Unload() =>
        scales = giltScales = plume = leg = talon = mist = diveHead = roarHead = glowMask = thunderOrb = null;

    public override void HitEffect(NPC.HitInfo hit)
    {
        // A first defeat must lead into the conversation, even on a predicted lethal hit.
        if (Main.netMode == NetmodeID.Server || NPC.life > 0 || !initialized || isSparring ||
            AzureLoongWorldSystem.Fate != AzureLoongFate.Slain)
            return;

        for (int i = 0; i < spine.Length; i += 2)
        {
            Vector2 lift = new(Sin(i * 2.4f) * 1.6f, -1 - i * 0.06f);
            Dust.NewDustPerfect(spine[i].Position, i % 6 == 0 ? DustID.GoldFlame : DustID.Electric,
                lift, Scale: 1.25f).noGravity = true;
        }
    }

    private void DrawCloudBanks(SpriteBatch batch, Vector2 screen, LoongBrush brush)
    {
        Texture2D cloud = mist.Value;
        if (State == Pose.Intro)
        {
            float gather = Smooth(Tick / (float)CloudBreak);
            float split = Smooth((Tick - CloudBreak) / 32f);
            float opacity = Smooth(Tick / 12f) * (1 - Smooth((Tick - RevealEnd) / (float)(IntroDuration - RevealEnd)));
            // Two opposing currents break open at the snout, trailing back along the neck.
            for (int i = 0; i < 8; i++)
            {
                int side = i % 2 == 0 ? 1 : -1;
                float drift = Sin(i * 2.4f + Clock);
                Vector2 p = NPC.Center + new Vector2(
                    HoverSide * (i * 18 - 42 + 132 * split) + side * 115 * (1 - gather),
                    side * (26 + 48 * split + i * 3) + drift * 14);
                Vector2 size = new Vector2(262 + i * 16, 104 + i * 8) * (0.55f + 0.45f * gather);
                Color ink = Color.Lerp(new Color(13, 26, 48), new Color(70, 122, 150), 0.5f + 0.4f * drift);
                batch.Draw(cloud, p - screen, null, ink * (opacity * 0.68f), 0.13f * drift,
                    cloud.Size() / 2, size / cloud.Size(), SpriteEffects.None, 0);
                brush.Trail(p + new Vector2(HoverSide * 84, side * 12), p,
                    23, Frost * (0.58f * opacity * gather));
            }
            int flash = Tick - CloudBreak;
            if (Tick is 15 or 16 or 29 || flash is >= 0 and < 9)
            {
                float power = flash < 0 ? 0.32f : 1 - flash / 9f;
                brush.Light(NPC.Center, 235, Frost * (power * 0.62f));
                brush.Light(NPC.Center, 132, Amber * power, true);
            }
            return;
        }
        if (!Fighting || SceneVisualArbitration.IsLucidSnapshotActive)
            return;

        // Follow the actual upper edge even under camera zoom. Never lay clouds
        // over the body or the lower three quarters of the viewport.
        Vector2 view = new(Main.screenWidth, Main.screenHeight);
        Vector2 span = view / Main.GameViewMatrix.Zoom;
        Vector2 origin = (view - span) / 2;
        float height = Min(140, span.Y * 0.16f);
        // The storm outlasts the giant silhouette as the dragon returns to normal size.
        float storm = Charged ? 1 : State == Pose.CloudTransition ? Smooth(Tick / 50f) : 0;
        float nearby = 1 - Smooth((Vector2.Distance(NPC.Center - screen, view / 2) - span.Length() / 2 - 420) / 480);
        if (nearby == 0)
            return;
        Color sky = Color.Lerp(new Color(77, 141, 157), new Color(20, 38, 74), storm);
        for (int i = 0; i < 8; i++)
        {
            float speed = (i & 1) == 0 ? 12 : 23;
            float u = i / 8f + (Clock * speed - screen.X * speed * 0.012f) / (span.X + 560);
            float x = (u - Floor(u)) * (span.X + 560) - 280;
            float y = height * (0.58f + 0.23f * Sin(i * 2.3f + Clock * 0.3f));
            Vector2 size = new(422 + i % 3 * 64, height);
            batch.Draw(cloud, origin + new Vector2(x, y), null, sky * (nearby * (0.15f + storm * 0.19f + Cloud * 0.16f)),
                0, cloud.Size() / 2, size / cloud.Size(), SpriteEffects.None, 0);
        }
    }

    private void DrawConductors(LoongBrush brush)
    {
        if (State == Pose.CloudTransition)
        {
            // The same three lock beats as Storm. No prediction of the six actual lanes.
            int phase = Tick < 150 ? Tick - 85 : Tick < 280 ? Tick - 215 : Tick - 345;
            if (phase is >= -44 and < 10)
            {
                float front = 51 - 43 * Smooth((phase + 44) / 44f);
                for (int i = 8; i < spine.Length; i += 2)
                {
                    float power = Max(0, 1 - Abs(front - i) / 9) * (1 - Smooth(phase / 10f));
                    if (power <= 0)
                        continue;
                    Vector2 p = spine[i].Position;
                    brush.Trail(spine[System.Math.Min(i + 3, 51)].Position, p, 45, Frost * power);
                    brush.Light(p, 134, Frost * (power * 0.32f));
                }
                if (phase >= 0)
                    brush.Light(spine[8].Position, 166, Amber * (1 - phase / 10f), true);
            }
            return;
        }
        if (State == Pose.Intro)
        {
            for (int i = 2; i < spine.Length; i += 4)
            {
                float edge = spine[i].Reveal;
                if (edge is > 0 and < 1)
                    brush.Light(spine[i].Position, 92, Frost * (edge * (1 - edge) * 2));
            }
            return;
        }
        if (!Fighting)
        {
            // Fade the last current down the back only for witnesses of the fall.
            // Recalling a pending conversation must not replay the defeat.
            if (Defeated && seenFight && Tick < 48)
            {
                for (int i = 4; i < spine.Length; i += 4)
                {
                    float fade = Max(0, 1 - Abs(Tick - i * 0.75f) / 10);
                    if (fade > 0)
                        brush.Trail(spine[i - 4].Position, spine[i].Position, 30, Frost * (fade * 0.64f));
                }
            }
            if (Defeated && Landed)
                brush.Light(NPC.Center + HeadOffset(16, -2), 72, Amber * (0.26f + 0.08f * Sin(Tick * 0.055f)));
            return;
        }

        Vector2 mouth = NPC.Center + MouthOffset;
        if (Breath > 0)
        {
            brush.Light(mouth, 120, Frost * (Breath * 0.66f));
            for (int side = -1; side <= 1; side += 2)
                brush.Trail(NPC.Center + HeadOffset(-40, side * 35), mouth, 22, Frost * (Breath * 0.8f));
        }
        if (Coiling && Tick >= BreathFirst && (Tick - BreathFirst) % BreathInterval < 7)
            brush.Light(mouth, 76, Amber * (1 - (Tick - BreathFirst) % BreathInterval / 7f), true);
        if (Gliding)
        {
            if (Tick < Windup)
                brush.Light(NPC.Center + HeadOffset(16, -2), 124, Frost * Smooth(Tick / (float)Windup));
            else
            {
                float gust = Min(1, NPC.velocity.Length() / 18);
                for (int side = -1; side <= 1; side += 2)
                    brush.Trail(NPC.Center + HeadOffset(-104, side * 47), NPC.Center + HeadOffset(-9, side * 31),
                        23, Frost * (0.65f * gust));
                if (Tick < Windup + 8)
                    brush.Light(NPC.Center + HeadOffset(16, -2), 96, Amber * (1 - (Tick - Windup) / 8f), true);
            }
        }
    }
}
