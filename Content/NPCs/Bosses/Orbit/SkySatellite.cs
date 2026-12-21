using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.Orbit;

[AutoloadBossHead]
public sealed class SkySatellite : ModNPC
{
    internal const int OrbitY = 240 * 16;

    // 160 tiles below the cloud platform at Y = 360.
    internal const int EngagementY = 520 * 16;
    private const int SweepTicks = 150;
    private int nextSnipeSlot;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 144;
        NPC.height = 52;
        NPC.aiStyle = -1;
        NPC.boss = NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
        NPC.lifeMax = 700;
        NPC.defense = 260;
        NPC.damage = 0;
        NPC.knockBackResist = 0;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    // Keep the game-mode multiplier but no additional multiplayer HP.
    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.defense = 260;
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            SelectCombatTarget();
            TrySnipe();
        }

        NPC.ai[0] = (NPC.ai[0] + 1) % 1200;
        if (NPC.ai[2] == 0)
        {
            float phase = NPC.ai[0] * MathHelper.TwoPi / 1200;
            FlyTo(new Vector2(FirmamentTerrain.LandingX * 16 + 720 * MathF.Sin(phase),
                OrbitY + 48 * MathF.Sin(phase * 4)));
        }
        else
        {
            Player target = Main.player[(int)NPC.ai[2] - 1];
            int tick = (int)NPC.ai[3];
            int side = tick < SweepTicks ? 1 : -1;
            int elapsed = tick % SweepTicks;
            Vector2 hover = target.Center + new Vector2(side * 320, -240 + 32 * MathF.Sin(elapsed * MathHelper.TwoPi / SweepTicks));
            hover.X = MathHelper.Clamp(hover.X, 32 * 16, (Main.maxTilesX - 32) * 16);
            hover.Y = Math.Max(hover.Y, 32 * 16);
            FlyTo(hover);
            NPC.ai[3] = (tick + 1) % (SweepTicks * 2);
            if (elapsed is >= 60 and <= 108 && elapsed % 12 == 0 && NPC.WithinRange(target.Center, 720f))
                FireLaser(target);
        }
        NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.008f, -0.16f, 0.16f);
    }

    private void FlyTo(Vector2 destination)
    {
        Vector2 desired = (destination - NPC.Center) * 0.08f;
        if (desired.LengthSquared() > 24 * 24)
            desired = Vector2.Normalize(desired) * 24;
        NPC.velocity = Vector2.Lerp(NPC.velocity, desired, 0.16f);
    }

    private static bool Available(Player player) =>
        player.active && !player.dead && !player.ghost &&
        (Main.netMode != NetmodeID.Server || Netplay.Clients[player.whoAmI].State == 10);

    private void SelectCombatTarget()
    {
        // Store slot + 1 so zero means patrol. Keep the same player in sight until they leave.
        if (NPC.ai[2] != 0)
        {
            Player current = Main.player[(int)NPC.ai[2] - 1];
            if (Available(current) && current.Center.Y <= EngagementY)
                return;
        }

        int next = 0;
        float nearest = float.MaxValue;
        foreach (Player player in Main.ActivePlayers)
        {
            if (!Available(player) || player.Center.Y > EngagementY)
                continue;
            float distance = NPC.DistanceSQ(player.Center);
            if (distance < nearest)
            {
                nearest = distance;
                next = player.whoAmI + 1;
            }
        }
        if (next != NPC.ai[2])
        {
            NPC.ai[2] = next;
            NPC.ai[3] = 0;
            NPC.netUpdate = true;
        }
    }

    private void FireLaser(Player target)
    {
        Vector2 muzzle = NPC.Bottom;
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item12, muzzle);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), muzzle, (target.Center - muzzle).SafeNormalize(Vector2.UnitY) * 7f,
                ProjectileID.SaucerLaser, 20, 0, Main.myPlayer);
    }

    private void TrySnipe()
    {
        if (++NPC.ai[1] < 180)
            return;
        NPC.ai[1] = 0;
        for (int step = 0; step < Main.maxPlayers; step++)
        {
            int slot = (nextSnipeSlot + step) % Main.maxPlayers;
            Player player = Main.player[slot];
            if (!Available(player) || player.Center.Y <= EngagementY)
                continue;

            nextSnipeSlot = (slot + 1) % Main.maxPlayers;
            Vector2 direction = Vector2.UnitY.RotatedByRandom(MathHelper.ToRadians(25));
            Projectile.NewProjectile(NPC.GetSource_FromAI(), player.Center, direction,
                ModContent.ProjectileType<OrbitalSnipe>(), 40, 0, Main.myPlayer, NPC.whoAmI, slot);
            break;
        }
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is OrbitalSnipe && shot.ai[0] == NPC.whoAmI)
                shot.Kill();
        ShatteredFirmamentSystem.DefeatSatellite();
    }
}
