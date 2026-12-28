using System;
using FracturedRefrain.Common.Visuals;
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
    private static Asset<Texture2D> hat, ballArt, diamond, wave, current;
    private const string Art = "FracturedRefrain/Common/Hardmode/Puff/";

    public override void Load()
    {
        if (Main.netMode == NetmodeID.Server || Main.dedServ) return;
        hat = ModContent.Request<Texture2D>(Art + "CaptainHat");
        ballArt = ModContent.Request<Texture2D>(Art + "RallyBall");
        // Both silhouettes are gameplay cues, including on the very first serve.
        const string vfx = "FracturedRefrain/Assets/VFX/";
        diamond = ModContent.Request<Texture2D>(vfx + "vfx_sparkle_diamond", AssetRequestMode.ImmediateLoad);
        wave = ModContent.Request<Texture2D>(vfx + "vfx_shockwave_ring", AssetRequestMode.ImmediateLoad);
        current = ModContent.Request<Texture2D>(vfx + "vfx_energy_beam", AssetRequestMode.ImmediateLoad);
    }

    public override void Unload() => hat = ballArt = diamond = wave = current = null;

    private Flight heard;
    private Act lastAct;
    private int lastPhase, surge;
    private void Signals()
    {
        UpdateCatchCue();
        RememberFinaleRays();
        surge = PuffRules.Surge(lastPhase, phase, surge);
        if (lastPhase != 0 && first.Pause > 0 && first.Phase != heard && first.Phase is Flight.Return or Flight.Relay)
        {
            SoundEngine.PlaySound(SoundID.Dolphin, first.Start);
            Dust.NewDustPerfect(first.Start, DustID.GoldFlame, Vector2.Zero);
        }
        if (!second.Idle && heard == Flight.Idle && second.Age < 3)
            SoundEngine.PlaySound(SoundID.Item56 with { Pitch = -.85f }, second.Landing);
        if (first.Phase is Flight.Serve or Flight.Relay && first.Age == first.Duration - PuffRules.Grace)
            SoundEngine.PlaySound(SoundID.Dolphin with { Pitch = .45f }, first.Landing);
        if (lastPhase != 0 && Move == Act.Stunned && lastAct != Move && Tick < BreakFrames)
        {
            SoundEngine.PlaySound(SoundID.Splash, NPC.Center);
            for (int i = 0; i < 32; i++)
                Dust.NewDustPerfect(NPC.Center, DustID.Water, (i * MathHelper.Pi / 16).ToRotationVector2() * 9);
        }
        heard = first.Phase;
        lastAct = Move;
        lastPhase = phase;
    }

    internal static void Stream(Vector2 a, Vector2 b, float width, Color color, bool solid = false)
    {
        // Keep the entire broad hazard inside its advertised width. Thin marks
        // get a feathered fringe, with the bright core on the same centreline.
        Rectangle crop = solid ? new(20, 22, 216, 20) : new(20, 0, 216, 64);
        Vector2 delta = b - a;
        Main.spriteBatch.Draw(current.Value, a, crop, color, delta.ToRotation(),
            new Vector2(0, crop.Height * .5f), new Vector2(delta.Length() / crop.Width,
                width * (solid ? 1 : 3) / crop.Height), SpriteEffects.None, 0);
    }

    internal static void Ring(Vector2 p, float radius, Color color) => Ripple(Main.spriteBatch, p, radius, color);

    private void Stage(SpriteBatch batch, Vector2 screen)
    {
        Vector2 mid = Court - screen;
        Color glow = phase == 3 ? Color.Gold : phase == 2 ? Color.Turquoise : Color.DeepSkyBlue;
        Vector2 ceiling = mid - Vector2.UnitY * HalfHeight;
        Stream(ceiling - Vector2.UnitX * HalfWidth, ceiling + Vector2.UnitX * HalfWidth, 3, glow * .55f);
        bool show = SceneVisualArbitration.CanShow(SceneVisualPriority.Boss);
        bool rally = Move == Act.Serve || Move == Act.Stunned && Tick < BreakFrames;
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 edge = mid + Vector2.UnitX * (i * HalfWidth);
            Vector2 h = Vector2.UnitY * HalfHeight;
            Stream(edge - h, edge + h, 19, glow * .26f);
            Stream(edge - h, edge + h, 4, Color.White);
        }
        if (show) Tide(batch, mid, glow, rally);
        if (Move == Act.Rings)
        {
            int passed = PuffRules.RingCue(Tick - Windup, Leg).Passed;
            for (int i = passed + 1; i <= Rings; i++)
            {
                Vector2 node = Node(i) - screen;
                bool next = i == passed + 1;
                Color tint = next ? Color.Gold : Color.DeepSkyBlue;
                Vector2 start = next ? NPC.Center - screen : Node(i - 1) - screen;
                Stream(start, node, next ? 5 : 3, tint * (next ? .86f : .56f));
                if (next)
                {
                    Ring(node, 47, Ink);
                    Vector2 travel = Vector2.Lerp(start, node, Charging ? .55f : Tick % 18 / 18f);
                    Drop(batch, travel, 9, 24, Color.LightYellow, (node - start).ToRotation() - MathHelper.PiOver2);
                }
                Ring(node, 44, tint);
                for (int j = 0; j < i; j++)
                    Drop(batch, node + new Vector2(j * 9 - (i - 1) * 4.5f, 0), 5, 16, Color.White);
            }
        }
        if (Move == Act.Jets && Tick <= 66)
        {
            Vector2 focus = aim - screen;
            Stream(new Vector2(mid.X, mid.Y - 580), focus, 31, Color.Gold * .26f);
            Ring(focus, 80 - Tick, Color.Gold);
            Stream(new(mid.X - 490, focus.Y), new(mid.X + 490, focus.Y), 5, Color.OrangeRed);
            if (Tick >= 36)
                Drop(batch, new(mid.X + side * 490 * ((Tick - 36) / 15f - 1), focus.Y), 10, 32,
                    Color.LightYellow, MathHelper.PiOver2);
        }
        if (rally) DrawRallyStage(batch, NPC.Center - screen, show);
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server) return false;
        Texture2D body = TextureAssets.Npc[Type].Value;
        Vector2 center = NPC.Center - screenPos;
        if (NPC.IsABestiaryIconDummy)
        {
            Rectangle idle = body.Frame(1, Main.npcFrameCount[Type]);
            batch.Draw(body, center, idle, Color.White, 0, idle.Size() / 2, .36f, SpriteEffects.None, 0);
            return false;
        }
        // A disconnect can leave the target slot empty until the replacement syncs.
        // Contact is still live on court, so keep showing the synced charge and balls.
        if (Match <= 0)
        {
            Rectangle idle = body.Frame(1, Main.npcFrameCount[Type]);
            batch.Draw(body, center, idle, Color.White, 0, idle.Size() / 2, 1f, SpriteEffects.None, 0);
            return false;
        }
        if (Playing) Stage(batch, screenPos);
        else if (SceneVisualArbitration.CanShow(SceneVisualPriority.Boss))
            Tide(batch, Court - screenPos, Color.Gold, false);
        bool stunned = Playing && Move == Act.Stunned;
        int frame = !Playing ? 3 : stunned ? 4 : Charging ? 2 : Move == Act.Serve ? 1 : 0;
        Rectangle source = body.Frame(1, Main.npcFrameCount[Type], 0, frame);
        // He backs into the wings. During the lock face the upcoming cut,
        // even though the movement that put him there goes the other way.
        int facing = !Playing ? NPC.spriteDirection : Move switch
        {
            Act.Entrance => 1,
            Act.Jets when Tick <= 66 => side,
            Act.Wave or Act.Finale => -side,
            _ => NPC.spriteDirection
        };
        SpriteEffects flip = facing == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (Playing && !stunned && Move != Act.Serve) Ring(center, 72, Charging ? Color.OrangeRed : Color.Aqua * .5f);
        if (Playing) WakeAndWindup(batch, center);
        batch.Draw(body, center, source, Color.White, 0, source.Size() / 2, 1f, flip, 0);
        if (!Playing)
        {
            if (hat is not { IsLoaded: true }) return false;
            TossHat(batch, center, facing, flip);
            return false;
        }
        DrawBall(batch, screenPos, first, false);
        DrawBall(batch, screenPos, second, true);
        return false;
    }
}
