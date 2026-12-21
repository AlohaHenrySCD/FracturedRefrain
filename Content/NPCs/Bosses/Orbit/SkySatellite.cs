using System;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.Orbit;

[AutoloadBossHead]
public sealed class SkySatellite : ModNPC
{
    internal const int OrbitY = 240 * 16;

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
        NPC.ai[0] = (NPC.ai[0] + 1) % 1200;
        float phase = NPC.ai[0] * MathHelper.TwoPi / 1200;
        Vector2 orbit = new(FirmamentTerrain.LandingX * 16 + 720 * MathF.Sin(phase), OrbitY + 48 * MathF.Sin(phase * 4));
        NPC.velocity = (orbit - NPC.Center) * 0.1f;

        if (Main.netMode == NetmodeID.MultiplayerClient || ++NPC.ai[1] < 180)
            return;
        NPC.ai[1] = 0;
        for (int step = 1; step <= Main.maxPlayers; step++)
        {
            int slot = (NPC.target + step) % Main.maxPlayers;
            Player player = Main.player[slot];
            if (!player.active || player.dead || player.ghost ||
                (Main.netMode == NetmodeID.Server && Netplay.Clients[slot].State != 10))
                continue;

            NPC.target = slot;
            NPC.netUpdate = true;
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
