using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class ForestGarden
{
    private static readonly Color Mint = new(127, 255, 224), Stop = new(255, 123, 143),
        Pollen = new(255, 224, 125), Petal = new(255, 173, 220);
    private Turn? lastPhase;
    private int lastCount;

    private Vector2 Perch()
    {
        Vector2 at = At(Goal) - Vector2.UnitY * 78;
        if (Phase == Turn.Run && !Retry && Age < 35)
        {
            float t = Age / 35f;
            at = Vector2.Lerp(At(Goal - 1) - Vector2.UnitY * 78, at, t);
            at.Y -= 46 * MathF.Sin(t * MathHelper.Pi);
        }
        if (Phase == Turn.Farewell)
            at.Y -= Math.Max(Age - 75, 0) * .90f;
        if (Phase != Turn.Watch)
            at.Y += 4 * MathF.Sin(Age * .065f);
        return at;
    }

    private int Pose => Phase switch
    {
        Turn.Wait => Age / 15 % 2,
        Turn.Run when !Retry && Age < 35 => 2,
        Turn.Run when Count == 3 => 4,
        Turn.Run => 3,
        Turn.Watch => 5,
        Turn.Late or Turn.Caught => 6,
        Turn.Bloom => 7,
        _ => 8
    };

    private Color Ink => Cue switch
    {
        Turn.Watch or Turn.Caught => Stop,
        Turn.Run when Count == 3 => Pollen,
        Turn.Bloom or Turn.Farewell => Petal,
        _ => Mint
    };

    private void Effects()
    {
        if (!Main.LocalPlayer.WithinRange(NPC.Center, 920))
            return;

        Lighting.AddLight(NPC.Center, Ink.ToVector3() * .88f);
        if (lastPhase != Phase)
        {
            lastCount = 0;
            lastPhase = Phase;
            if (Phase == Turn.Run && !Retry && OnTrail(Main.LocalPlayer))
                JourneyCard.Show(Text("Title"), Text("Round" + Goal), Mint);
            if (Phase == Turn.Watch)
                SoundEngine.PlaySound(SoundID.Item37 with { Pitch = .36f, Volume = .68f }, NPC.Center);
            if (Phase is Turn.Caught or Turn.Late)
                SoundEngine.PlaySound(SoundID.Item16 with { Pitch = -.48f }, NPC.Center);
            if (Phase is Turn.Bloom or Turn.Farewell)
            {
                if (Phase == Turn.Farewell && OnTrail(Main.LocalPlayer))
                    JourneyCard.Show(Text("Seventeen"), Text("Won"), Petal);
                SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -.12f + .22f * Goal }, NPC.Center);
                for (int n = 0; n < 28; n++)
                {
                    Vector2 ray = (MathHelper.TwoPi * n / 28).ToRotationVector2();
                    ForestGuide.Spark(At(Goal) - Vector2.UnitY * 32 + ray * 14, ray * 2.2f - Vector2.UnitY,
                        n % 2 == 0 ? Petal : Pollen);
                }
            }
        }
        if (Phase == Turn.Run && Count != lastCount)
        {
            lastCount = Count;
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -.45f + .25f * Count, Volume = .80f }, NPC.Center);
        }
        if (Age % 4 == 0 && Cue is Turn.Wait or Turn.Run or Turn.Late or Turn.Watch)
        {
            foreach (int side in (ReadOnlySpan<int>)[-1, 1])
            {
                Vector2 edge = At(Goal) + new Vector2(side * 44, -4);
                ForestGuide.Spark(edge, new Vector2(-side * .34f, -1.5f), Ink);
            }
        }
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (!ForestStory.Exploring || Main.netMode == NetmodeID.Server)
            return false;
        var art = TextureAssets.Npc[Type].Value;
        Vector2 pos = NPC.Center - screenPos;
        float alpha = Phase == Turn.Farewell ? MathHelper.Clamp((155 - Age) / 58f, 0, 1) : 1;
        batch.Draw(art, pos, art.Frame(1, 9, 0, Pose), Color.White * alpha,
            0, new Vector2(32), 1, SpriteEffects.None, 0);

        string label = Cue switch
        {
            Turn.Wait when Main.LocalPlayer.WithinRange(NPC.Center, 380) => "Invite",
            Turn.Run => Count switch { 1 => "One", 2 => "Two", _ => "Three" },
            Turn.Watch => "Freeze",
            Turn.Late => "Late",
            Turn.Caught => "Caught",
            Turn.Bloom => "Bloom",
            _ => null
        };
        if (label != null && !Main.hideUI)
            Utils.DrawBorderString(batch, Text(label), pos - Vector2.UnitY * 46, Ink,
                Phase is Turn.Run or Turn.Watch ? 1.23f : .95f, .5f, .5f);

        if (Phase == Turn.Farewell)
            Release(batch, screenPos);
        return false;
    }

    // One folded moth per passenger, gathering in a ring before flying west.
    private void Release(SpriteBatch batch, Vector2 screenPos)
    {
        var art = ModContent.Request<Texture2D>(Art + "PaperMoth").Value;
        for (int i = 0; i < 17; i++)
        {
            float t = (Age - 2 * i) / 170f;
            if (t <= 0 || t >= 1)
                continue;
            Vector2 start = At(i % Flowers.Length) - new Vector2(0, 28);
            float angle = MathHelper.TwoPi * (i / 17f + t);
            Vector2 orbit = At(Goal) + new Vector2(107 * MathF.Cos(angle), -92 + 69 * MathF.Sin(angle));
            float fly = Math.Min(1, t * 2.45f);
            Vector2 at = Vector2.Lerp(start, orbit, MathHelper.SmoothStep(0, 1, fly));
            at.Y -= 88 * MathF.Sin(fly * MathHelper.Pi);
            at += new Vector2(-360, -172) * MathHelper.SmoothStep(0, 1, (t - .62f) / .38f);
            float opacity = Math.Min(1, Math.Min(t * 8, (1 - t) * 6));
            batch.Draw(art, at - screenPos, art.Frame(1, 4, 0, (Age / 4 + i) % 4),
                (i % 2 == 0 ? Pollen : Petal) * opacity, .36f * MathF.Sin(angle),
                new Vector2(12, 10), 1, SpriteEffects.None, 0);
        }
    }
}
