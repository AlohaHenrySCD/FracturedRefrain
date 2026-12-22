using System;
using System.IO;
using FracturedRefrain.Common.Systems.SkyAi;
using FracturedRefrain.Content.Items.Materials;
using FracturedRefrain.Content.Projectiles.SkyAi.Neon;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.SkyAi.Neon;

[AutoloadBossHead]
public sealed class NeonBoss : SkyAiBoss
{
    public override SkyAiKind Kind => SkyAiKind.Neon;
    protected override int DropItemType => ModContent.ItemType<DarkOrb>();
    protected override int BaseLife => 4000;
    protected override int BaseDefense => 60;
    protected override Point BossHitbox => new(36, 44);

    private static readonly Color Lilac = new(185, 163, 255);
    private static readonly Color Pink = new(255, 157, 218);
    private static LocalizedText dodge;
    private int lastCue, trailTicks;
    private float trailOpacity;
    private const int DeckSize = 20;
    private const int DodgeCount = 17;
    private uint dodgeMask;
    private int cursor;
    private (int Identity, int Type, uint Until)[] cooldowns;

    protected override void SetBossStaticDefaults()
    {
        NPCID.Sets.TrailingMode[Type] = 1;
        NPCID.Sets.TrailCacheLength[Type] = 7;
        dodge = this.GetLocalization("Dodge", () => "MISS");
    }

    internal override void OnAttackStart()
    {
        // NextAttack is authority-only and syncs the new mask with the attack sequence.
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        uint mask = 0;
        int remaining = DodgeCount;
        for (int i = 0; i < DeckSize; i++)
            if (Main.rand.Next(DeckSize - i) < remaining)
            {
                mask |= 1u << i;
                remaining--;
            }
        dodgeMask = mask;
    }

    protected override void WriteExtraBossAI(BinaryWriter writer) => writer.Write(dodgeMask);

    protected override void ReadExtraBossAI(BinaryReader reader)
    {
        uint mask = reader.ReadUInt32();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            dodgeMask = mask < (1u << DeckSize) && System.Numerics.BitOperations.PopCount(mask) == DodgeCount ? mask : 0;
    }

    protected override void OnEncounterEnd(SkyAiSession session, bool victory) => ResetDodge();

    internal void ResetDodge()
    {
        dodgeMask = 0;
        cooldowns = null;
        cursor = trailTicks = 0;
        trailOpacity = 0;
    }

    internal void ClearProjectileSlot(int slot)
    {
        if (cooldowns != null && (uint)slot < cooldowns.Length)
            cooldowns[slot] = default;
    }

    // CanBeHitBy* runs even for distant attacks. Reject repeats here, draw only after collision.
    protected override bool AcceptItem(Player player, Item item) =>
        player.whoAmI != Main.myPlayer || dodgeMask != 0 && player.CanHitNPCWithMeleeHit(NPC.whoAmI);

    protected override bool AcceptProjectile(Projectile projectile)
    {
        if (projectile.owner != Main.myPlayer)
            return true;
        if (dodgeMask == 0 || (uint)projectile.whoAmI >= Main.maxProjectiles)
            return false;
        if (cooldowns == null)
            return true;
        var last = cooldowns[projectile.whoAmI];
        return last.Identity != projectile.identity || last.Type != projectile.type ||
            unchecked((int)(Main.GameUpdateCount - last.Until)) >= 0;
    }

    internal bool AllowCollision(Player player)
    {
        if (player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return true;
        if (DrawHit())
            return true;
        // Vanilla resets these per-target timers when the next swing starts.
        player.SetMeleeHitCooldown(NPC.whoAmI, player.itemAnimation);
        return false;
    }

    internal bool AllowCollision(Projectile projectile)
    {
        if (projectile.owner != Main.myPlayer || Main.netMode == NetmodeID.Server)
            return true;
        int ticks = projectile.penetrate == 1 ? 30 :
            projectile.usesLocalNPCImmunity && projectile.localNPCHitCooldown > 0
                ? Math.Clamp(projectile.localNPCHitCooldown, 6, 30) : 12;
        cooldowns ??= new (int, int, uint)[Main.maxProjectiles];
        cooldowns[projectile.whoAmI] = (projectile.identity, projectile.type, unchecked(Main.GameUpdateCount + (uint)ticks));
        return DrawHit();
    }

    private bool DrawHit()
    {
        int index = (Main.myPlayer * 7 + cursor) % DeckSize;
        cursor = (cursor + 1) % DeckSize;
        if ((dodgeMask & (1u << index)) == 0)
            return true;
        ShowDodge();
        return false;
    }

    private static int Interval(SkyAiSession s) => s.Attack switch { 0 => 36, 1 => 60, _ => 144 };
    private static int Charge(SkyAiSession s) => s.Attack switch { 0 => 20, 1 => NeonRail.Warning, _ => 24 };
    private static int Duration(SkyAiSession s) => s.Attack switch { 0 => 144, 1 => 120, _ => 144 };
    private static int Speed(SkyAiSession s) => (s.Attack == 0 ? 14 : 12) + (s.SecondPhase ? 2 : 0);

    private static Vector2 PositionAt(SkyAiSession s, int t)
    {
        if (s.Attack != 0)
            return s.At(0, s.Attack == 1 ? -18 : 0);
        int step = t / Interval(s);
        return s.At((s.SecondPhase ? -1 : 1) * (step * 16 - 24), -38 + step * 3);
    }

    // The formation steps as one. Both previews and shots use the same three muzzles.
    private static (Vector2 Origin, Vector2 Direction) Shot(SkyAiSession s, int t, int index)
    {
        Vector2 center = PositionAt(s, t);
        Vector2 aim = (s.Aim - center).SafeNormalize(Vector2.UnitY);
        if (s.Attack == 2)
        {
            float turns = (t - Charge(s)) / 120f * (s.SecondPhase ? -1.5f : 1f);
            return (center, aim.RotatedBy(MathHelper.TwoPi * turns + MathHelper.Pi * index));
        }
        int lane = index - 1;
        return (center + new Vector2(lane * 176, lane * 48), aim);
    }

    protected override void RunAttack(SkyAiSession s)
    {
        int t = s.Tick, beat = t % Interval(s);
        NPC.velocity = Vector2.Zero;
        NPC.Center = PositionAt(s, t);
        if (beat == 0)
        {
            if (SkyAiEncounterSystem.IsMember(s.Target, Kind, s.Id))
                s.Aim = Main.player[s.Target].Center;
            s.Sync();
            if (s.Attack == 1)
                SpawnRails(s);
        }

        int elapsed = beat - Charge(s);
        bool fire = s.Attack switch
        {
            0 => elapsed == 0 || elapsed == 8 || s.SecondPhase && elapsed == 14,
            2 => elapsed >= 0 && elapsed % (s.SecondPhase ? 4 : 5) == 0,
            _ => false
        };
        if (fire)
        {
            for (int i = 0; i < (s.Attack == 0 ? 3 : 2); i++)
            {
                var (origin, direction) = Shot(s, t, i);
                int variant = i + (s.Attack == 2 && elapsed % 20 != 0 ? 2 : 0);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, direction * Speed(s),
                    ModContent.ProjectileType<NeonShard>(), 26, 0, Main.myPlayer, s.BossSlot, 0, variant);
            }
        }
        if (t >= Duration(s) - 1)
            s.NextAttack((s.Attack + 1) % 3);
    }

    private void SpawnRails(SkyAiSession s)
    {
        Rectangle arena = SkyAiLayout.Arena(s.Center);
        Vector2 center = s.At(0, 0);
        int spacing = s.SecondPhase ? 12 * 16 : 16 * 16;
        for (int axis = 0; axis < 2; axis++)
        {
            bool horizontal = axis == 0;
            Vector2 normal = horizontal ? Vector2.UnitY : Vector2.UnitX;
            float extent = (horizontal ? arena.Height : arena.Width) * 8f;
            float offset = Math.Clamp(Vector2.Dot(s.Aim - center, normal), -extent + 16, extent - 16);
            int inward = offset < 0 ? 1 : -1;
            bool straddle = s.SecondPhase && Math.Abs(offset) + spacing < extent - 16;
            for (int i = 0; i < (s.SecondPhase ? 3 : 2); i++)
            {
                float lane = offset + (i - (straddle ? 1 : 0)) * inward * spacing;
                Projectile.NewProjectile(NPC.GetSource_FromAI(), center + normal * lane,
                    horizontal ? Vector2.UnitX : Vector2.UnitY, ModContent.ProjectileType<NeonRail>(),
                    34, 0, Main.myPlayer, s.BossSlot, 0, i * 2 + axis);
            }
        }
    }

    public override void PostAI()
    {
        if (Main.netMode == NetmodeID.Server || Session is not { Valid: true, Fighting: true } s)
            return;

        // SkyAiBoss advances the clock after RunAttack. Tick 0 awaits the first lock.
        if (s.Tick > 0)
        {
            int t = Math.Min(s.Tick - 1, Duration(s) - 1);
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                NPC.Center = PositionAt(s, t);
                NPC.netOffset = Vector2.Zero;
            }
            NPC.spriteDirection = s.Aim.X >= NPC.Center.X ? 1 : -1;
            int cue = s.AttackSeq * 4 + t / Interval(s);
            if (lastCue != cue)
            {
                lastCue = cue;
                if (t % Interval(s) < 5)
                {
                    Sparks(6);
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.55f, Volume = 0.5f }, NPC.Center);
                }
            }
        }
        trailOpacity = MathHelper.Clamp(trailOpacity + (trailTicks > 0 ? 0.25f : -0.1f), 0, 1);
        if (trailTicks > 0)
            trailTicks--;
    }

    private void ShowDodge()
    {
        if (Main.netMode == NetmodeID.Server || Session is not { Fighting: true } s ||
            SkyAiEncounterSystem.LocalSession != s)
            return;
        CombatText.NewText(NPC.Hitbox, Lilac, dodge.Value);
        if (trailTicks == 0)
        {
            Sparks(4);
            SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.5f, Volume = 0.22f }, NPC.Center);
        }
        trailTicks = 6;
    }

    private void Sparks(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / count) * 2f;
            Dust.NewDustPerfect(NPC.Center + velocity * 8, DustID.TintableDustLighted, velocity,
                80, i % 2 == 0 ? Lilac : Pink, 0.9f).noGravity = true;
        }
    }

    protected override int AttackFrame(SkyAiSession s)
    {
        int beat = Math.Max(0, s.Tick - 1) % Interval(s);
        return beat < Charge(s) ? (s.Attack == 2 ? 6 : 4) : beat < Charge(s) + 12 ? 5 : 1;
    }

    protected override void DrawBossBehind(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (trailOpacity <= 0 || Session is not { Valid: true, Fighting: true })
            return;
        Texture2D body = TextureAssets.Npc[Type].Value;
        Rectangle frame = new(0, NPC.frame.Y, body.Width, body.Height / 8);
        Vector2 origin = frame.Size() / 2;
        SpriteEffects flip = NPC.spriteDirection > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        for (int age = 6; age >= 2; age -= 2)
        {
            Vector2 past = NPC.oldPos[age];
            // Leave no copies at the previous firing point after a teleport.
            if (past == Vector2.Zero || Vector2.DistanceSquared(past, NPC.position) > 192 * 192)
                continue;
            Vector2 pos = past + NPC.Size / 2 - screenPos;
            if (past == NPC.position)
                pos.X -= NPC.spriteDirection * age * 2;
            Color tint = Color.Lerp(Lilac, Pink, age / 6f);
            batch.Draw(body, pos, frame, tint * ((8 - age) * 0.025f * trailOpacity),
                NPC.rotation, origin, NPC.scale, flip, 0);
        }
    }

    protected override void DrawBossExtra(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Session is not { Valid: true, Fighting: true } s || s.Attack == 1 || s.Tick <= 0 || s.Tick > Duration(s))
            return;
        int t = s.Tick - 1, beat = t % Interval(s);
        if (beat >= Charge(s))
            return;
        float intensity = 0.30f + 0.55f * beat / Charge(s);
        for (int i = 0; i < (s.Attack == 0 ? 3 : 2); i++)
        {
            var (muzzle, direction) = Shot(s, t - beat + Charge(s), i);
            Vector2 start = muzzle - screenPos;
            Color color = i % 2 == 0 ? Lilac : Pink;
            NeonRail.Strip(batch, start, direction, 320, 12, color * (intensity * 0.22f));
            NeonRail.Strip(batch, start, direction, 320, 2, color * intensity);
            for (int arm = 0; arm < 4; arm++)
                NeonRail.Strip(batch, start, (MathHelper.PiOver2 * arm).ToRotationVector2(),
                    18 - 9 * intensity, 3, Color.White * intensity);
        }
    }
}
