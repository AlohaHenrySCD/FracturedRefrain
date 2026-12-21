using System;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Common.Systems.SkyAi.ChatGPT;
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
    protected override int BaseLife => 1600;
    protected override int BaseDefense => 30;
    protected override Point BossHitbox => new(36, 44);

    private const int Pins = 0, Pull = 1, Settle = 2;
    private int initialLife;
    private byte completed;
    private bool finishing;

    protected override void SetBossStaticDefaults() =>
        NPCID.Sets.SpecificDebuffImmunity[Type][BuffID.SoulDrain] = true;

    protected override void OnEncounterStart(SkyAiSession s)
    {
        initialLife = NPC.lifeMax;
        completed = 0;
        finishing = false;
        s.Stage = 1;
    }

    private int Floor(SkyAiSession s)
    {
        int maximum = Main.netMode == NetmodeID.MultiplayerClient ? NPC.lifeMax : initialLife;
        return Math.Max(1, (int)((long)maximum * (4 - s.Stage) / 4));
    }

    protected override bool CanReceiveHit(SkyAiSession s) =>
        s.Attack == Pins && !s.Locked && NPC.life > Floor(s);

    protected override void AdjustHit(ref NPC.HitModifiers modifiers)
    {
        if (Session is { Fighting: true } s)
            modifiers.SetMaxDamage(Math.Max(1, NPC.life - Floor(s)));
    }

    public override void UpdateLifeRegen(ref int damage)
    {
        if (Session is { Locked: true })
            NPC.lifeRegen = NPC.lifeRegenCount = 0;
    }

    // SkyAiBoss calls this on the authority from HitEffect, AI and CheckDead.
    protected override void OnLifeChanged(SkyAiSession s)
    {
        if (finishing)
            return;
        int floor = Floor(s);
        if (!s.Locked && NPC.life > floor)
            return;

        NPC.life = floor;
        if (s.Locked)
            return;

        NPC.dontTakeDamage = s.Locked = true;
        NPC.lifeRegenCount = 0;
        s.NextAttack(Pull);
        SkyAiEncounterSystem.ClearProjectiles(s);
        foreach (Player p in s.Members)
        {
            if (!SkyAiEncounterSystem.IsMember(p.whoAmI, Kind, s.Id))
                continue;
            if (!SkyAiEncounterSystem.SendEvent(p, 3, s.Stage, ChatGPTLink.Duration))
            {
                SkyAiEncounterSystem.Finish(s, false);
                return;
            }
        }
    }

    protected override bool CanFinish(SkyAiSession s) => finishing && completed == 4;

    protected override void RunAttack(SkyAiSession s)
    {
        if (s.Attack == Pins)
        {
            RunPins(s);
            return;
        }

        MoveTo(s.At(0, -20), 18);
        if (s.Attack == Pull)
        {
            if (s.Tick == 0)
                CastThread(s, s.Stage >= 3 ? 1 : 0);
            if (s.Tick == 48 && s.Stage >= 3)
                CastThread(s, 2);
            if (s.Tick == 209)
                s.NextAttack(Settle);
            return;
        }

        if (s.WaitingForAck || finishing)
            return;
        completed = s.Stage;
        if (completed < 4)
        {
            s.Stage++;
            s.Locked = false;
            s.NextAttack(Pins);
            return;
        }

        // CheckDead re-enters OnLifeChanged. Only this transition may bypass the 1 HP floor.
        finishing = true;
        NPC.life = 0;
        NPC.checkDead();
    }

    private void RunPins(SkyAiSession s)
    {
        if (s.Tick == 0)
            s.Pattern ^= 1;
        MoveTo(s.At(s.Pattern == 0 ? -30 : 30, -18), 14);
        int beat = s.Tick % 60;
        if (beat == 0)
        {
            if (SkyAiEncounterSystem.IsMember(s.Target, Kind, s.Id))
                s.Aim = Main.player[s.Target].Center;
            NPC.spriteDirection = s.Aim.X > NPC.Center.X ? 1 : -1;
            s.Sync();
        }
        if (beat == 30)
        {
            Vector2 direction = (s.Aim - NPC.Center).SafeNormalize(Vector2.UnitY);
            int radius = s.Stage >= 3 ? 2 : 1;
            for (int i = -radius; i <= radius; i++)
            {
                Vector2 velocity = direction.RotatedBy(MathHelper.ToRadians(16 * i)) * (s.Stage >= 3 ? 14 : 12);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity,
                    ModContent.ProjectileType<ChatGPTPin>(), 18, 0, Main.myPlayer, s.BossSlot);
            }
        }
        if (s.Tick == 119)
            s.NextAttack(Pins);
    }

    private void CastThread(SkyAiSession s, int variant) =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), s.At(0, 0), Vector2.Zero,
            ModContent.ProjectileType<ChatGPTThread>(), 22, 0, Main.myPlayer, s.BossSlot, 0, variant);

    protected override int AttackFrame(SkyAiSession s) => s.Attack != Pins ? 6 :
        s.Tick % 60 < 30 ? 4 : s.Tick % 60 < 42 ? 5 : 0;

    protected override void DrawBossExtra(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server || Session is not { Valid: true, Fighting: true } s)
            return;
        if (s.Attack == Pins && s.Tick % 60 < 30)
        {
            Vector2 aim = s.Aim - screenPos;
            float radius = 24 - s.Tick % 60 * .5f;
            ChatGPTLink.Line(batch, NPC.Center - screenPos, aim, 2, ChatGPTLink.Pink * .6f);
            for (int i = 0; i < 4; i++)
            {
                Vector2 dir = (MathHelper.PiOver2 * i + MathHelper.PiOver4).ToRotationVector2();
                ChatGPTLink.Line(batch, aim + dir * (radius - 7), aim + dir * radius, 3, ChatGPTLink.Mint);
            }
        }

        if (!s.Locked && SkyAiEncounterSystem.LocalSession != s)
            return;
        foreach (Player p in s.Members)
        {
            if (!SkyAiEncounterSystem.IsMember(p.whoAmI, Kind, s.Id))
                continue;
            int age = p.whoAmI == Main.myPlayer ? p.GetModPlayer<SkyAiChatGPTPlayer>().LinkAge(s) :
                s.Attack == Pull ? s.Tick : -1;
            if (age is >= 0 and < ChatGPTLink.Duration)
                ChatGPTLink.DrawStrings(batch, screenPos, NPC, p, age);
        }
    }
}
