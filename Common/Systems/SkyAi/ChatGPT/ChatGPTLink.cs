using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.NPCs.Bosses.SkyAi.ChatGPT;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi.ChatGPT;

// SkyAiBoss seals the ModNPC scaling hook. Apply only the puppet's replacement
// multiplier in the following GlobalNPC hook, leaving other encounters untouched.
public sealed class ChatGPTScaling : GlobalNPC
{
    public override bool AppliesToEntity(NPC entity, bool lateInstantiation) => entity.ModNPC is ChatGPTBoss;

    public override void ApplyDifficultyAndPlayerScaling(NPC npc, int numPlayers, float balance, float bossAdjustment) =>
        ((ChatGPTBoss)npc.ModNPC).ScaleLife(numPlayers, balance);
}

public sealed class ChatGPTLink : ModSystem
{
    public override bool IsLoadingEnabled(Mod mod) => SkyAiWorldSystem.ChallengeEnabled(SkyAiKind.ChatGPT);

    internal const int FlashTicks = 21;

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.Server && !Main.gameMenu && Main.myPlayer < Main.maxPlayers)
            Main.LocalPlayer.GetModPlayer<SkyAiChatGPTPlayer>().FlushRecoil();
    }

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

    private static bool BlockDrain(Entity victim) => victim is NPC { ModNPC: ChatGPTBoss };

    private static void VampireHeal(On_Projectile.orig_vampireHeal orig, Projectile self, int dmg, Vector2 position, Entity victim)
    {
        if (!BlockDrain(victim))
            orig(self, dmg, position, victim);
    }

    private static void GhostHeal(On_Projectile.orig_ghostHeal orig, Projectile self, int dmg, Vector2 position, Entity victim)
    {
        if (!BlockDrain(victim))
            orig(self, dmg, position, victim);
    }

    private static Vector2 Chest(Player player) => player.Center - Vector2.UnitY * (5 * player.gravDir);

    internal static void Pulse(Player player, bool sound)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Vector2 center = Chest(player);
        if (sound)
            SoundEngine.PlaySound(SoundID.Item27 with { Volume = .42f, Pitch = .32f }, center);
        for (int i = 0; i < 12; i++)
        {
            Vector2 radial = (MathHelper.TwoPi * i / 12).ToRotationVector2();
            Dust.NewDustPerfect(center + radial * 21, DustID.TintableDustLighted,
                radial * -2.5f, 20, Pink, 1.45f).noGravity = true;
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
        float beat = tick / (float)FlashTicks;
        float slack = 26 * beat;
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
                Line(batch, last, next, 10, new Color(255, 32, 136) * (.48f * pulse));
                Line(batch, last, next, 3 + 2 * pulse, new Color(255, 86, 158) * pulse);
                Line(batch, last, next, 2, Color.White * pulse);
                last = next;
            }
            Vector2 knot = Vector2.Lerp(start, end, beat);
            knot.Y += slack * 4 * beat * (1 - beat);
            Line(batch, knot - Vector2.One * 3, knot + Vector2.One * 3, 8, Mint * pulse);
        }
    }
}
