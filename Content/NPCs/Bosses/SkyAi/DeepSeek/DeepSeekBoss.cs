using System;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Projectiles.SkyAi.DeepSeek;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.SkyAi.DeepSeek;

[AutoloadBossHead]
public sealed class DeepSeekBoss : SkyAiBoss
{
    public override SkyAiKind Kind => SkyAiKind.DeepSeek;
    protected override int DropItemType => ModContent.ItemType<WaterOrb>();
    protected override int BaseLife => 3600;
    protected override int BaseDefense => 90;
    protected override Point BossHitbox => new(40, 44);

    private uint?[] lastHit;
    private int collision, regenRemainder;

    protected override void OnEncounterStart(SkyAiSession session)
    {
        lastHit = new uint?[Main.maxPlayers];
        collision = regenRemainder = 0;
    }

    protected override void AdjustHit(ref NPC.HitModifiers modifiers) => modifiers.FinalDamage *= 0.08f;

    public override void UpdateLifeRegen(ref int damage)
    {
        if (NPC.lifeRegen >= 0)
            return;

        // Carry the signed remainder of 2/25 across ticks. Vanilla spends 120 units per HP
        // in chunks of "damage" HP, with a separate one-HP path for damage == 0.
        long scaled = 2L * NPC.lifeRegen + regenRemainder;
        NPC.lifeRegen = (int)(scaled / 25);
        regenRemainder = (int)(scaled % 25);
        if (damage > 0)
            damage = Math.Max(1, (int)(2L * damage / 25));
    }

    internal bool TryHeal(Player player, int variant)
    {
        int i = player.whoAmI;
        if (Main.netMode == NetmodeID.MultiplayerClient ||
            !SkyAiEncounterSystem.IsMember(i, Kind, Session.Id) ||
            lastHit[i] is uint last && unchecked(Main.GameUpdateCount - last) < 24 ||
            !SkyAiEncounterSystem.SendEvent(player, 2, variant, collision + 1))
            return false;

        collision++;
        lastHit[i] = Main.GameUpdateCount;
        return true;
    }

    protected override void RunAttack(SkyAiSession s)
    {
        switch (s.Attack)
        {
            case 0:
                MoveTo(s.At(s.AttackSeq % 2 == 1 ? -36 : 36, -20), 18);
                if (s.Tick % 50 == 0)
                    LockAim(s);
                if (s.Tick % 50 == 24)
                {
                    int count = s.SecondPhase ? 7 : 5;
                    for (int i = -count / 2; i <= count / 2; i++)
                        Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                            DropDirection(s, i) * (s.SecondPhase ? 14 : 12), ModContent.ProjectileType<DeepSeekDrop>(),
                            0, 0, Main.myPlayer, s.BossSlot);
                }
                if (s.Tick == 149)
                    s.NextAttack(1);
                break;

            case 1:
                MoveTo(s.At(0, -22), 14);
                if (s.Tick is 0 or 90)
                {
                    LockAim(s);
                    // Travel together so two independently aimed gaps never cross and seal the arena.
                    int side = s.AttackSeq % 2 == 0 ? -1 : 1;
                    float y = s.Aim.Y;
                    if (s.SecondPhase)
                    {
                        if (SkyAiEncounterSystem.IsMember(s.Target, s.Kind, s.Id))
                            y += Main.player[s.Target].velocity.Y * 12;
                    }
                    Rectangle arena = SkyAiLayout.Arena(s.Center);
                    y = Math.Clamp(y, (arena.Top + 12) * 16, (arena.Bottom - 12) * 16);
                    float x = s.At(0, 0).X + side * (arena.Width * 8 - DeepSeekWave.PipeWidth / 2);
                    SpawnWave(s, new Vector2(x, y), new Vector2(-side * DeepSeekWave.Speed, 0),
                        s.SecondPhase ? DeepSeekWave.Narrow : DeepSeekWave.Wide);
                }
                if (s.Tick == 179)
                    s.NextAttack(2);
                break;

            case 2:
                MoveTo(s.At(0, 0), 16);
                if (s.Tick == 0 || s.SecondPhase && s.Tick == 18)
                {
                    LockAim(s);
                    SpawnWave(s, s.Aim, Vector2.Zero, DeepSeekWave.Well);
                }
                if (s.Tick == (s.SecondPhase ? 71 : 53))
                    s.NextAttack(0);
                break;
        }
    }

    private static void LockAim(SkyAiSession s)
    {
        if (SkyAiEncounterSystem.IsMember(s.Target, s.Kind, s.Id))
            s.Aim = Main.player[s.Target].Center;
        s.Sync();
    }

    private Vector2 DropDirection(SkyAiSession s, int i)
    {
        int turn = (s.Tick / 50 + s.AttackSeq) % 2 == 0 ? 18 : -18;
        return (s.Aim - NPC.Center).SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.ToRadians(14 * i + turn));
    }

    private void SpawnWave(SkyAiSession s, Vector2 origin, Vector2 velocity, int variant) =>
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, velocity, ModContent.ProjectileType<DeepSeekWave>(),
            0, 0, Main.myPlayer, s.BossSlot, 0, variant);

    protected override int AttackFrame(SkyAiSession s) => s.Attack switch
    {
        0 => s.Tick % 50 < 24 ? 4 : 5,
        1 => s.Tick % 90 < DeepSeekWave.PipeWarning ? 4 : 5,
        _ => 6
    };

    protected override void DrawBossExtra(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Session is not { Fighting: true, Attack: 0 } s || s.Tick % 50 >= 24)
            return;

        float charge = s.Tick % 50 / 24f;
        int spread = s.SecondPhase ? 3 : 2;
        for (int i = -spread; i <= spread; i++)
        {
            Vector2 dir = DropDirection(s, i);
            Vector2 pos = NPC.Center - screenPos + dir * (58 - 26 * charge);
            batch.Draw(TextureAssets.MagicPixel.Value, pos, new Rectangle(0, 0, 1, 1),
                new Color(72, 200, 255) * (0.15f + 0.25f * charge), dir.ToRotation(),
                new Vector2(0, 0.5f), new Vector2(88 + 120 * charge, 14), SpriteEffects.None, 0);
            batch.Draw(TextureAssets.MagicPixel.Value, pos, new Rectangle(0, 0, 1, 1),
                new Color(180, 255, 238), MathHelper.PiOver4, new Vector2(0.5f),
                4 + 6 * charge, SpriteEffects.None, 0);
        }
    }
}
