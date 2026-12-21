using System;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.ChatGPT;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.ChatGPT;

public sealed class ChatGPTLink : ModSystem
{
    internal const int Duration = 180;
    internal static readonly Color Pink = new(244, 154, 175);
    internal static readonly Color Mint = new(225, 255, 240);

    public override void Load()
    {
        if (Main.dedServ)
            return;
        On_Projectile.vampireHeal += VampireHeal;
        On_Projectile.ghostHeal += GhostHeal;
    }

    public override void Unload()
    {
        if (Main.dedServ)
            return;
        On_Projectile.vampireHeal -= VampireHeal;
        On_Projectile.ghostHeal -= GhostHeal;
    }

    private static bool BlockDrain(Projectile source, Entity victim) =>
        victim is NPC { ModNPC: ChatGPTBoss { Session: { Valid: true, Fighting: true } s } } &&
        s.Boss.NPC == victim && SkyAiEncounterSystem.IsMember(source.owner, SkyAiKind.ChatGPT, s.Id);

    private static void VampireHeal(On_Projectile.orig_vampireHeal orig, Projectile self, int dmg, Vector2 position, Entity victim)
    {
        if (!BlockDrain(self, victim))
            orig(self, dmg, position, victim);
    }

    private static void GhostHeal(On_Projectile.orig_ghostHeal orig, Projectile self, int dmg, Vector2 position, Entity victim)
    {
        if (!BlockDrain(self, victim))
            orig(self, dmg, position, victim);
    }

    private static Vector2 Chest(Player player) => player.Center - Vector2.UnitY * (5 * player.gravDir);

    internal static void Pulse(Player player, int tick)
    {
        if (Main.netMode == NetmodeID.Server || (tick - 1) % 30 != 0 && tick != Duration)
            return;
        Vector2 center = Chest(player);
        SoundEngine.PlaySound(SoundID.Item27 with { Volume = .42f, Pitch = -.45f + tick / 300f }, center);
        for (int i = 0; i < 8; i++)
        {
            Vector2 radial = (MathHelper.TwoPi * i / 8).ToRotationVector2();
            Dust.NewDustPerfect(center + radial * 14, DustID.TintableDustLighted,
                radial * (tick == Duration ? 2f : -1f), 40, Pink, 1.15f).noGravity = true;
        }
    }

    // Screen-space endpoints. Use a single texel so widths match the collision band.
    internal static void Line(SpriteBatch batch, Vector2 start, Vector2 end, float width, Color tint)
    {
        Vector2 span = end - start;
        batch.Draw(TextureAssets.MagicPixel.Value, start, new Rectangle(0, 0, 1, 1), tint,
            span.ToRotation(), new Vector2(0, .5f), new Vector2(span.Length(), width), SpriteEffects.None, 0);
    }

    internal static void DrawStrings(SpriteBatch batch, Vector2 screenPos, NPC boss, Player player, int tick)
    {
        Vector2 end = Chest(player) - screenPos;
        float beat = tick % 30 / 30f;
        float slack = 36 * (1 - MathHelper.SmoothStep(0, 1, Math.Min(1, tick / 36f)));
        int segments = slack > 0 ? 12 : 1;
        float pulse = 1 - beat;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 start = boss.Center + new Vector2(22 * side, -21) - screenPos;
            Vector2 last = start;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vector2 next = Vector2.Lerp(start, end, t);
                next.Y += slack * 4 * t * (1 - t);
                Line(batch, last, next, 4, new Color(92, 32, 64) * .6f);
                Line(batch, last, next, 1.5f + pulse, Pink);
                last = next;
            }
            Vector2 knot = Vector2.Lerp(start, end, beat);
            knot.Y += slack * 4 * beat * (1 - beat);
            Line(batch, knot - Vector2.One * 3, knot + Vector2.One * 3, 8, Mint);
        }
    }
}
