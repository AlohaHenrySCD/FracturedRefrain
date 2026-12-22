using System;
using System.IO;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.ChatGPT;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Projectiles.SkyAi.ChatGPT;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.SkyAi.ChatGPT;

[AutoloadBossHead]
public sealed class ChatGPTBoss : SkyAiBoss
{
    public override SkyAiKind Kind => SkyAiKind.ChatGPT;
    protected override int DropItemType => ModContent.ItemType<LightOrb>();
    protected override int BaseLife => 1600;
    protected override int BaseDefense => 30;
    protected override Point BossHitbox => new(36, 44);

    private const int Pins = 0, Cut = 1, Wheel = 2;
    private int scaledPlayers;
    internal int SoloScaledLifeMax { get; private set; }

    protected override void SetBossStaticDefaults() =>
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.SoulDrain] = true;

    internal void ScaleLife(int numPlayers, float balance)
    {
        // SkyAiBoss has already applied difficulty (including FTW) and vanilla balance.
        SoloScaledLifeMax = Math.Max(1, (int)MathF.Round(NPC.lifeMax / balance));
        scaledPlayers = Math.Clamp(numPlayers, 1, Main.maxPlayers);
        NPC.lifeMax = SoloScaledLifeMax * scaledPlayers;
    }

    protected override void OnEncounterStart(SkyAiSession s)
    {
        // Classic can skip expert scaling altogether.
        if (scaledPlayers == 0)
            ScaleLife(NPC.GetActivePlayerCount(), 1f);
        // Journey applies the strength slider after the GlobalNPC hook.
        SoloScaledLifeMax = Math.Max(1, (int)MathF.Round(NPC.lifeMax / (float)scaledPlayers));
        NPC.life = NPC.lifeMax = SoloScaledLifeMax * scaledPlayers;
    }

    protected override void WriteExtraBossAI(BinaryWriter writer) => writer.Write(SoloScaledLifeMax);

    protected override void ReadExtraBossAI(BinaryReader reader)
    {
        int solo = reader.ReadInt32();
        if (Main.netMode == NetmodeID.MultiplayerClient && solo > 0)
            SoloScaledLifeMax = solo;
    }

    public override void UpdateLifeRegen(ref int damage)
    {
        if (NPC.lifeRegen < 0)
        {
            NPC.lifeRegen = 0;
            damage = 0;
        }
        NPC.lifeRegenCount = Math.Max(0, NPC.lifeRegenCount);
    }

    protected override void OnLifeChanged(SkyAiSession s)
    {
        if (NPC.life <= NPC.lifeMax / 2)
        {
            s.SecondPhase = true;
            s.Stage = 2;
        }
    }

    protected override void RunAttack(SkyAiSession s)
    {
        switch (s.Attack)
        {
            case Pins: RunPins(s); break;
            case Cut: RunCuts(s); break;
            case Wheel: RunWheel(s); break;
        }
    }

    private void RunPins(SkyAiSession s)
    {
        int side = (s.AttackSeq / 3) % 2 == 0 ? -1 : 1;
        MoveTo(s.At(side * 30, -18), 14);
        Rectangle arena = SkyAiLayout.Arena(s.Center);
        const int spacing = 80;
        Vector2 center = s.At(0, 0);
        if (s.Tick == 0)
        {
            // Freeze the rails for both volleys, including a mid-pattern phase transition.
            s.Pattern = (byte)(s.SecondPhase ? 6 : 5);
            float half = (s.Pattern - 1) * spacing * .5f;
            s.Aim = Vector2.Clamp(s.Aim, new Vector2(arena.Left * 16 + 120, arena.Top * 16 + half + 24),
                new Vector2(arena.Right * 16 - 120, arena.Bottom * 16 - half - 24));
            NPC.spriteDirection = -side;
            s.Sync();
        }

        bool vertical = s.Pattern == 6;
        int wave = s.Tick - (s.Tick >= 96 ? 96 : 36);
        if (s.Tick == 0 || wave is 0 or 14 || vertical && wave == 28)
        {
            for (int i = 0; i < s.Pattern; i++)
            {
                Vector2 lane = new(center.X, s.Aim.Y + (i - (s.Pattern - 1) * .5f) * spacing);
                Rail(s, lane, Vector2.UnitX, arena.Width * 8 - 18, ChatGPTThread.Track);
            }
            if (vertical)
                for (int i = -1; i <= 1; i += 2)
                    Rail(s, new Vector2(s.Aim.X + i * 96, center.Y), Vector2.UnitY,
                        arena.Height * 8 - 18, ChatGPTThread.VerticalTrack);
        }
        if (s.Tick is 28 or 72 or 116 or 160 or 204)
            Fan(s, 1, 0);
        if (s.Tick == ChatGPTThread.TrackTicks - 1)
            s.NextAttack(Cut);
    }

    private void Rail(SkyAiSession s, Vector2 center, Vector2 axis, int radius, int variant)
    {
        if (s.Tick == 0)
        {
            Thread(s, center, variant);
            return;
        }
        for (int sign = -1; sign <= 1; sign += 2)
            Pin(s, center - axis * (sign * radius), axis * (sign * (s.Pattern == 6 ? 17 : 15)));
    }

    private void RunCuts(SkyAiSession s)
    {
        MoveTo(s.At(0, -20), 18);
        const int period = 40;
        if (s.Tick % period == 0)
        {
            Vector2 center = s.At(0, 0);
            Cross(s, center, true);
            Cross(s, center, false);
            if (SkyAiEncounterSystem.IsMember(s.Target, Kind, s.Id))
            {
                Vector2 mark = Main.player[s.Target].Center;
                if (s.Inside(mark))
                {
                    Cross(s, mark, s.Tick / period % 2 == 0);
                    if (s.SecondPhase)
                        Cross(s, mark, s.Tick / period % 2 != 0);
                }
            }
        }
        if (s.Tick % period == 10)
            Fan(s, 5, 10);
        if (s.Tick == 4 * period - 1)
            s.NextAttack(Wheel);
    }

    private void Cross(SkyAiSession s, Vector2 center, bool diagonal)
    {
        Thread(s, center, diagonal ? ChatGPTThread.Down : ChatGPTThread.Horizontal);
        Thread(s, center, diagonal ? ChatGPTThread.Up : ChatGPTThread.Vertical);
    }

    private void RunWheel(SkyAiSession s)
    {
        Vector2 center = s.At(0, 0);
        MoveTo(center, 18);
        const int settle = 20;
        if (s.Tick == settle)
        {
            int spokes = s.SecondPhase ? 4 : 3;
            for (int i = 0; i < spokes; i++)
                Thread(s, center, (spokes == 4 ? ChatGPTThread.WheelFour : ChatGPTThread.WheelThree) + i);
        }
        int elapsed = s.Tick - settle;
        if (elapsed >= 0 && elapsed % 32 == 0)
            Fan(s, elapsed % 64 == 0 ? 3 : 5, 11);
        if (elapsed == ChatGPTThread.WheelTicks - 1)
            s.NextAttack(Pins);
    }

    private void Fan(SkyAiSession s, int count, int spread)
    {
        if (!SkyAiEncounterSystem.IsMember(s.Target, Kind, s.Id))
            return;
        Player target = Main.player[s.Target];
        float lead = Math.Clamp(NPC.Distance(target.Center) / 17f, 0, 22);
        Vector2 aim = (target.Center + target.velocity * lead - NPC.Center).SafeNormalize(Vector2.UnitY);
        NPC.spriteDirection = aim.X < 0 ? -1 : 1;
        for (int i = -count / 2; i <= count / 2; i++)
            Pin(s, NPC.Center, aim.RotatedBy(MathHelper.ToRadians(i * spread)) * 17);
    }

    private void Pin(SkyAiSession s, Vector2 origin, Vector2 velocity) =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity,
            ModContent.ProjectileType<ChatGPTPin>(), 18, 0, Main.myPlayer, s.BossSlot);

    private void Thread(SkyAiSession s, Vector2 origin, int variant) =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, Vector2.Zero,
            ModContent.ProjectileType<ChatGPTThread>(), ChatGPTThread.IsTrack(variant) ? 0 : 22,
            0, Main.myPlayer, s.BossSlot, 0, variant);

    protected override int AttackFrame(SkyAiSession s) =>
        s.Attack != Pins ? 6 : s.Tick < 36 ? 4 : s.Tick < 125 ? 5 : 0;

    protected override void DrawBossExtra(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || Session is not { Fighting: true } s ||
            SkyAiEncounterSystem.LocalSession != s)
            return;
        Player player = Main.LocalPlayer;
        int age = player.GetModPlayer<SkyAiChatGPTPlayer>().FlashAge;
        if (age < ChatGPTLink.FlashTicks)
            ChatGPTLink.DrawStrings(batch, screenPos, NPC, player, age);
    }
}
