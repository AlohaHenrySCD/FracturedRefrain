using System;
using System.IO;
using FracturedRefrain.Common.Systems.SkyAi;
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
    protected override int BaseLife => 4000;
    protected override int BaseDefense => 60;
    protected override Point BossHitbox => new(36, 44);

    private static readonly Color Cyan = new(32, 220, 236);
    private static readonly Color Pink = new(255, 76, 172);
    private static LocalizedText dodge;
    private int lastCue, dodgeFlash;
    private const int DeckSize = 25;
    private const int DodgeCount = 20;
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
        cursor = dodgeFlash = 0;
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

    private bool Afterimages => dodgeFlash > 0 || NPC.frameCounter % 6 < 4;

    private static int Interval(SkyAiSession s) => s.Attack switch { 0 => 40, 1 => 60, _ => 30 };
    private static int Charge(SkyAiSession s) => s.Attack switch { 0 => 20, 1 => NeonRail.Warning, _ => 18 };
    private static int HalfFan(SkyAiSession s) => s.SecondPhase ? 3 : 2;
    private static int Speed(SkyAiSession s) => (s.Attack == 0 ? 14 : 16) + (s.SecondPhase ? 2 : 0);
    private static Vector2 Ray(Vector2 source, Vector2 aim, int i) =>
        (aim - source).SafeNormalize(Vector2.UnitY).RotatedBy(MathHelper.ToRadians(12 * i));

    // Reconstruct each leg from the same clock on both peers. The long crossing takes
    // more than 30 ticks, so the last dash starts at its actual endpoint.
    private static Vector2 PositionAt(SkyAiSession s, int t)
    {
        int side = s.SecondPhase ? -1 : 1;
        if (s.Attack == 0)
            return t < 40 ? s.At(-40 * side, -18) : t < 80 ? s.At(40 * side, -8) : s.At(0, -24);
        Vector2 position = s.At(0, -18);
        if (s.Attack == 1)
            return position;
        for (int leg = 0; leg < 3 && t >= 0; leg++, t -= 30)
        {
            Vector2 end = leg == 2 ? s.At(0, -16) : s.At((leg == 0 ? -32 : 32) * side, 0);
            Vector2 delta = end - position;
            float distance = 28 * Math.Min(30, t + 1);
            position += delta.LengthSquared() <= distance * distance ? delta : Vector2.Normalize(delta) * distance;
        }
        return position;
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
                SpawnRails(s, t == 0);
        }
        if (s.Attack != 1 && beat == Charge(s))
        {
            int half = HalfFan(s);
            for (int i = -half; i <= half; i++)
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, Ray(NPC.Center, s.Aim, i) * Speed(s),
                    ModContent.ProjectileType<NeonShard>(), 26, 0, Main.myPlayer, s.BossSlot, 0, i + half);
        }
        if (t >= (s.Attack == 2 ? 89 : 119))
            s.NextAttack((s.Attack + 1) % 3);
    }

    private void SpawnRails(SkyAiSession s, bool horizontal)
    {
        Rectangle arena = SkyAiLayout.Arena(s.Center);
        Vector2 center = s.At(0, 0);
        float middle = horizontal ? center.Y : center.X;
        float extent = (horizontal ? arena.Height : arena.Width) * 8f;
        float offset = Math.Clamp((horizontal ? s.Aim.Y : s.Aim.X) - middle, -extent, extent - 1);
        Vector2 axis = horizontal ? Vector2.UnitX : Vector2.UnitY;
        Vector2 normal = horizontal ? Vector2.UnitY : Vector2.UnitX;
        for (int i = 0; i < (s.SecondPhase ? 2 : 1); i++)
        {
            Projectile.NewProjectile(NPC.GetSource_FromAI(), center + normal * offset, axis,
                ModContent.ProjectileType<NeonRail>(), 34, 0, Main.myPlayer, s.BossSlot, 0, i);
            offset += offset < 0 ? 14 * 16 : -14 * 16;
        }
    }

    public override void PostAI()
    {
        if (Main.netMode == NetmodeID.Server || Session is not { Valid: true, Fighting: true } s)
            return;

        // SkyAiBoss advances the clock after RunAttack. Tick 0 awaits the first lock.
        if (s.Tick > 0)
        {
            int t = Math.Min(s.Tick - 1, s.Attack == 2 ? 89 : 119);
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                NPC.Center = PositionAt(s, t);
                NPC.netOffset = Vector2.Zero;
            }
            NPC.spriteDirection = s.Aim.X >= NPC.Center.X ? 1 : -1;
            int cue = s.AttackSeq * 3 + t / Interval(s);
            if (lastCue != cue)
            {
                lastCue = cue;
                if (t % Interval(s) < 5)
                {
                    Sparks(10);
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.55f, Volume = 0.5f }, NPC.Center);
                }
            }
        }
        if (dodgeFlash > 0)
            dodgeFlash--;
    }

    private void ShowDodge()
    {
        if (Main.netMode == NetmodeID.Server || Session is not { Fighting: true } s ||
            SkyAiEncounterSystem.LocalSession != s)
            return;
        dodgeFlash = 8;
        CombatText.NewText(NPC.Hitbox, Cyan, dodge.Value);
        Sparks(12);
        SoundEngine.PlaySound(SoundID.Item93 with { Pitch = 0.5f, Volume = 0.35f }, NPC.Center);
    }

    private void Sparks(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = Vector2.UnitX.RotatedBy(MathHelper.TwoPi * i / count) * 4f;
            Dust.NewDustPerfect(NPC.Center + velocity * 4, DustID.TintableDustLighted, velocity,
                40, i % 2 == 0 ? Cyan : Pink, 1.2f).noGravity = true;
        }
    }

    protected override int AttackFrame(SkyAiSession s)
    {
        int beat = Math.Max(0, s.Tick - 1) % Interval(s);
        return beat < Charge(s) ? (s.Attack == 2 ? 6 : 4) : beat < Charge(s) + 12 ? 5 : 1;
    }

    public override Color? GetAlpha(Color drawColor) =>
        Session is { Fighting: true } && Afterimages ? drawColor * (dodgeFlash > 0 ? 0.25f : 0.52f) : null;

    protected override void DrawBossExtra(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Session is not { Valid: true, Fighting: true } s)
            return;
        Texture2D body = TextureAssets.Npc[Type].Value;
        Rectangle frame = new(0, NPC.frame.Y, body.Width, body.Height / 8);
        Vector2 origin = frame.Size() / 2;
        Vector2 pos = NPC.Center - screenPos;
        SpriteEffects flip = NPC.spriteDirection > 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (Afterimages)
        {
            for (int age = 6; age >= 2; age -= 2)
            {
                Vector2 past = NPC.oldPos[age] == Vector2.Zero ? NPC.position : NPC.oldPos[age];
                Vector2 drift = new(age == 4 ? -6 : age + 1, age - 4);
                drift.X *= 1f + dodgeFlash * 0.35f;
                Color tint = age == 4 ? Pink : Cyan;
                batch.Draw(body, past + NPC.Size / 2 - screenPos + drift, frame, tint * (0.60f - age * 0.05f),
                    NPC.rotation, origin, NPC.scale, flip, 0);
            }
        }
        else
        {
            for (int i = 0; i < 4; i++)
                batch.Draw(body, pos + Vector2.UnitX.RotatedBy(i * MathHelper.PiOver2) * 2, frame,
                    new Color(130, 245, 255, 0), NPC.rotation, origin, NPC.scale, flip, 0);
            batch.Draw(body, pos, frame, Color.White, NPC.rotation, origin, NPC.scale, flip, 0);
            batch.Draw(ModContent.Request<Texture2D>(Texture + "_Glow").Value, pos, frame,
                new Color(255, 255, 255, 0), NPC.rotation, origin, NPC.scale, flip, 0);
        }

        if (s.Attack == 1 || s.Tick <= 0 || s.Tick > (s.Attack == 2 ? 90 : 120))
            return;
        int t = s.Tick - 1, beat = t % Interval(s);
        if (beat >= Charge(s))
            return;
        Vector2 muzzle = PositionAt(s, t - beat + Charge(s));
        int half = HalfFan(s);
        float intensity = 0.30f + 0.55f * beat / Charge(s);
        for (int i = -half; i <= half; i++)
        {
            Vector2 direction = Ray(muzzle, s.Aim, i);
            Vector2 start = muzzle - screenPos + direction * 24;
            float length = Speed(s) * NeonShard.Lifetime - 24;
            Color color = i % 2 == 0 ? Cyan : Pink;
            NeonRail.Strip(batch, start, direction, length, 12, color * (intensity * 0.12f));
            NeonRail.Strip(batch, start, direction, length, 2, color * intensity);
        }
    }
}
