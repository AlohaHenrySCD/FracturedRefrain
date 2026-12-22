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

    private const int Pins = 0, Cut = 1;
    private const byte DoubleCut = 2;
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
        if (s.Attack == Pins)
        {
            RunPins(s);
            return;
        }

        MoveTo(s.At(0, -20), 18);
        if (s.Tick == 0)
        {
            // Alternate the opening cut each cycle. Phase two always pairs X with +.
            s.Pattern = s.SecondPhase ? DoubleCut : (byte)((s.AttackSeq / 2 - 1) % 2);
            CastCut(s, s.Pattern != 1);
            s.Sync();
        }
        if (s.Tick == 60 && s.Pattern == DoubleCut)
            CastCut(s, false);
        if (s.Tick >= (s.Pattern == DoubleCut ? 119 : 71))
            s.NextAttack(Pins);
    }

    private void RunPins(SkyAiSession s)
    {
        int side = (s.AttackSeq / 2) % 2 == 0 ? -1 : 1;
        MoveTo(s.At(side * 30, -18), 14);
        Rectangle arena = SkyAiLayout.Arena(s.Center);
        const int spacing = 9 * 16;
        if (s.Tick == 0)
        {
            // Freeze both the lanes and their shot directions until the next pattern.
            s.Pattern = (byte)(s.SecondPhase ? 4 : 3);
            s.Aim = new Vector2(s.At(0, 0).X, Math.Clamp(s.Aim.Y,
                arena.Top * 16 + spacing + 24, arena.Bottom * 16 - (s.Pattern - 2) * spacing - 24));
            NPC.spriteDirection = -side;
            s.Sync();
        }

        bool rail = s.Tick == 0;
        if (rail || s.Tick is 42 or 59 or 76)
        {
            for (int i = 0; i < s.Pattern; i++)
            {
                Vector2 lane = s.Aim + Vector2.UnitY * ((i - 1) * spacing);
                if (rail)
                    Thread(s, lane, ChatGPTThread.Track);
                else
                {
                    int from = s.Pattern == 4 && (i + (s.Tick - 42) / 17) % 2 != 0 ? -side : side;
                    lane.X += from * (arena.Width * 8 - 18);
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), lane, new Vector2(-from * 20, 0),
                        ModContent.ProjectileType<ChatGPTPin>(), 18, 0, Main.myPlayer, s.BossSlot);
                }
            }
        }
        if (s.Tick == ChatGPTThread.TrackTicks - 1)
            s.NextAttack(Cut);
    }

    private void CastCut(SkyAiSession s, bool diagonal)
    {
        Vector2 center = s.At(0, 0);
        Thread(s, center, diagonal ? ChatGPTThread.Down : ChatGPTThread.Horizontal);
        Thread(s, center, diagonal ? ChatGPTThread.Up : ChatGPTThread.Vertical);
    }

    private void Thread(SkyAiSession s, Vector2 origin, int variant) =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, Vector2.Zero,
            ModContent.ProjectileType<ChatGPTThread>(), variant == ChatGPTThread.Track ? 0 : 22,
            0, Main.myPlayer, s.BossSlot, 0, variant);

    protected override int AttackFrame(SkyAiSession s) =>
        s.Attack == Cut ? 6 : s.Tick < 42 ? 4 : s.Tick < 84 ? 5 : 0;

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
