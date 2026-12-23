using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Puff;

public sealed partial class PuffCaptain
{
    private void Signals()
    {
        Cue(first);
        Cue(second);
        if (Belly is 120 or 180)
            SoundEngine.PlaySound(SoundID.Splash, NPC.Center);

        static void Cue(Ball ball)
        {
            if (ball.Idle || ball.Phase == Flight.Return) return;
            if (ball.Age == 1)
                SoundEngine.PlaySound(SoundID.Item56, ball.Start);
            if (ball.Age == ball.Duration - 12)
                SoundEngine.PlaySound(SoundID.Dolphin, ball.Landing);
        }
    }

    private const string Art = "FracturedRefrain/Common/Hardmode/Puff/";

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Texture2D body = TextureAssets.Npc[Type].Value;
        bool bowing = !Playing && Perfect;
        bool serving = first is { Phase: Flight.Serve, Age: < 24 } || second is { Phase: Flight.Serve, Age: < 24 };
        int frame = bowing ? 3 : Belly > 0 ? 2 : serving ? 1 : 0;
        Rectangle source = body.Frame(1, Main.npcFrameCount[Type], 0, frame);
        int facing = NPC.spriteDirection;
        float bow = bowing ? MathF.Sin(MathHelper.Pi * (1 + Tick / (float)BowTime)) : 0;
        float angle = facing * bow * .35f;
        SpriteEffects flip = facing == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (!bowing && Belly > 0) flip |= SpriteEffects.FlipVertically;
        Vector2 center = NPC.Center - screenPos;
        batch.Draw(body, center, source, Color.White, angle, source.Size() / 2, 1f, flip, 0);
        if (bowing)
        {
            var hat = ModContent.Request<Texture2D>(Art + "CaptainHat", AssetRequestMode.ImmediateLoad).Value;
            Vector2 offset = new(facing * (38 + 18 * bow), -22 - 60 * bow);
            batch.Draw(hat, center + offset, null, Color.White, -angle, hat.Size() / 2, 1f, flip, 0);
        }

        if (!Playing) return false;
        var flag = ModContent.Request<Texture2D>(Art + "CourtFlag", AssetRequestMode.ImmediateLoad).Value;
        for (int side = -1; side <= 1; side += 2)
            batch.Draw(flag, Court - screenPos + Vector2.UnitX * (side * HalfWidth), null, Color.White,
                0, new Vector2(side > 0 ? flag.Width - 4 : 4, flag.Height), 1f,
                side > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        DrawBall(batch, screenPos, first, Color.Aqua);
        DrawBall(batch, screenPos, second, Color.Gold);
        return false;
    }

    private void DrawBall(SpriteBatch batch, Vector2 screenPos, Ball ball, Color color)
    {
        if (ball.Idle) return;
        if (ball.Phase != Flight.Return)
        {
            if (ball.Phase == Flight.Relay) color = Color.LawnGreen;
            var ring = ModContent.Request<Texture2D>(Art + "LandingRing", AssetRequestMode.ImmediateLoad).Value;
            float left = Math.Max(0, 1 - (float)ball.Age / ball.Duration);
            Vector2 size = new Vector2(Reach * 2, 32) / ring.Size();
            Vector2 mark = ball.Landing - screenPos;
            batch.Draw(ring, mark, null, color, 0, ring.Size() / 2, size, SpriteEffects.None, 0);
            batch.Draw(ring, mark, null, Color.White * .8f, 0, ring.Size() / 2,
                size * (1 + 1.6f * left), SpriteEffects.None, 0);
        }
        var beachBall = ModContent.Request<Texture2D>(Art + "RallyBall", AssetRequestMode.ImmediateLoad).Value;
        batch.Draw(beachBall, ball.Position(NPC.Center) - screenPos, null, Color.Lerp(Color.White, color, .55f),
            ball.Age * .11f, beachBall.Size() / 2, 1f, SpriteEffects.None, 0);
    }
}
