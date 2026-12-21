using System;
using System.IO;
using FracturedRefrain.Common.Subworlds;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.NPCs.Bosses.Orbit;

[AutoloadBossHead]
public sealed class SkySatellite : ModNPC
{
    internal const int OrbitY = 240 * 16;

    // 160 tiles below the cloud platform at Y = 360.
    internal const int EngagementY = 520 * 16;
    private enum Phase { Approach, Volley, Sweep, Align, Cannon, Cooldown }
    private Phase State => (Phase)NPC.ai[1];
    private int Tick => (int)NPC.ai[0];
    private Vector2 Lens => NPC.Center + new Vector2(0, 4).RotatedBy(NPC.rotation);
    private bool broken, cannonDue, showedBreak;
    private int snipeTimer;
    private int nextSnipeSlot;

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MPAllowedEnemies[Type] = false;
        NPCID.Sets.NeedsExpertScaling[Type] = true;
        NPCID.Sets.DontDoHardmodeScaling[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 92;
        NPC.height = 56;
        NPC.aiStyle = -1;
        NPC.boss = NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
        NPC.lifeMax = 12000;
        NPC.defense = 2000;
        NPC.damage = 0;
        NPC.knockBackResist = 0;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * balance);
        NPC.defense = 2000;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers) =>
        modifiers.FinalDamage *= broken || NPC.life * 2 <= NPC.lifeMax ? 0.85f : 0.55f;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(broken);
        writer.Write(cannonDue);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        broken = reader.ReadBoolean();
        cannonDue = reader.ReadBoolean();
    }

    public override bool CheckActive() => false;

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (!broken && NPC.life * 2 <= NPC.lifeMax)
            {
                broken = true;
                NPC.netUpdate = true;
            }
            if (State != Phase.Cannon && State != Phase.Cooldown)
                SelectCombatTarget();
            TrySnipe();
        }

        NPC.ai[0]++;
        if (NPC.ai[2] == 0)
        {
            float phase = Tick % 1200 * MathHelper.TwoPi / 1200;
            FlyTo(new Vector2(FirmamentTerrain.LandingX * 16 + 720 * MathF.Sin(phase),
                OrbitY + 48 * MathF.Sin(phase * 4)));
        }
        else
            Fight(Main.player[(int)NPC.ai[2] - 1]);

        // Keep wings and thrusters inside the world, even during a sweep.
        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X, 80 - NPC.Center.X, Main.maxTilesX * 16 - 80 - NPC.Center.X);
        NPC.velocity.Y = Math.Max(NPC.velocity.Y, 64 - NPC.Center.Y);
        NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.008f, -0.16f, 0.16f);
        if (Main.netMode != NetmodeID.Server)
            Effects();
    }

    private void Enter(Phase next)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        NPC.ai[0] = 0;
        NPC.ai[1] = (int)next;
        NPC.netUpdate = true;
    }

    private void Fight(Player target)
    {
        float side = NPC.ai[3];
        Vector2 hover = target.Center + new Vector2(side * 380, -260 + 22 * MathF.Sin(Tick * 0.05f));
        hover.X = MathHelper.Clamp(hover.X, 96, Main.maxTilesX * 16 - 96);
        hover.Y = Math.Max(hover.Y, 96);
        switch (State)
        {
            case Phase.Approach:
                FlyTo(hover);
                if (Tick >= 24 && NPC.WithinRange(hover, 140))
                    Enter(Phase.Volley);
                break;
            case Phase.Volley:
                FlyTo(hover);
                if (Tick is >= 25 and <= 85 && (Tick - 25) % 10 == 0)
                    FireLaser((target.Center + target.velocity * 9 - Lens).SafeNormalize(Vector2.UnitY) * 10, 30);
                if (Tick >= 105)
                    Enter(Phase.Sweep);
                break;
            case Phase.Sweep:
                NPC.velocity = Vector2.Lerp(NPC.velocity, new Vector2(-side * 22,
                    MathHelper.Clamp((hover.Y - NPC.Center.Y) * 0.08f, -9, 9)), 0.22f);
                if (Tick <= 41 && (Tick - 1) % 8 == 0)
                    FireLaser(new Vector2(side * 2.5f, 8), 32);
                if (Tick >= 42 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.ai[3] = -side;
                    bool fire = broken || cannonDue;
                    cannonDue = !fire;
                    Enter(fire ? Phase.Align : Phase.Approach);
                }
                break;
            case Phase.Align:
                Vector2 above = target.Center - new Vector2(0, 330);
                above.Y = Math.Max(above.Y, 96);
                FlyTo(above);
                if (Tick >= 24 && NPC.WithinRange(above, 120) && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.velocity = Vector2.Zero;
                    NPC.rotation = 0;
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), Lens, (target.Center - Lens).SafeNormalize(Vector2.UnitY),
                        ModContent.ProjectileType<SatelliteMainBeam>(), 48, 0, Main.myPlayer, NPC.whoAmI);
                    Enter(Phase.Cannon);
                }
                break;
            case Phase.Cannon:
                NPC.velocity = Vector2.Zero;
                if (Tick >= SatelliteMainBeam.Duration)
                    Enter(Phase.Cooldown);
                break;
            case Phase.Cooldown:
                NPC.velocity = new Vector2(0, MathF.Sin(Tick * MathHelper.TwoPi / 60) * 0.7f);
                if (Tick >= 60)
                    Enter(Phase.Approach);
                break;
        }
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
            NPC.ai[3] = next == 0 || NPC.Center.X >= Main.player[next - 1].Center.X ? 1 : -1;
            Enter(Phase.Approach);
        }
    }

    // SaucerLaser has one extra update, so velocity 10 travels 20 pixels per tick.
    private void FireLaser(Vector2 velocity, int damage)
    {
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(SoundID.Item12, Lens);
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), Lens, velocity, ProjectileID.SaucerLaser, damage, 0, Main.myPlayer);
    }

    private void Effects()
    {
        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 jet = NPC.Center + new Vector2(side * 32, 24).RotatedBy(NPC.rotation);
            Dust.NewDustPerfect(jet, DustID.Electric, new Vector2(-NPC.velocity.X * 0.15f, 3), Scale: 0.65f).noGravity = true;
        }
        if (broken && !showedBreak)
        {
            showedBreak = true;
            SoundEngine.PlaySound(SoundID.NPCDeath14, NPC.Center);
            for (int i = 0; i < 40; i++)
                Dust.NewDustPerfect(Lens, i % 2 == 0 ? DustID.Iron : DustID.Electric,
                    Main.rand.NextVector2Circular(9, 9), Scale: 1.5f);
        }
        if (broken && Main.rand.NextBool(3))
            Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.Electric);
        if (State == Phase.Cooldown)
            Dust.NewDustPerfect(Lens, Tick % 4 == 0 ? DustID.Torch : DustID.Smoke,
                new Vector2(Main.rand.NextFloat(-1, 1), -2));
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D body = TextureAssets.Npc[Type].Value;
        spriteBatch.Draw(body, NPC.Center - screenPos, null, drawColor, NPC.rotation, body.Size() / 2,
            NPC.scale, SpriteEffects.None, 0);
        float charge = State switch
        {
            Phase.Volley => Math.Min(Tick / 24f, 1),
            Phase.Cannon => Math.Min(Tick / (float)SatelliteMainBeam.Charge, 1),
            Phase.Cooldown => Math.Max(0, 1 - Tick / 60f),
            _ => 0
        };
        Texture2D glow = TextureAssets.Extra[ExtrasID.ThePerfectGlow].Value;
        Color tint = State == Phase.Cooldown ? new Color(255, 100, 10, 0) : new Color(255, 12, 20, 0);
        spriteBatch.Draw(glow, Lens - screenPos, null, tint * (0.35f + charge), 0,
            glow.Size() / 2, (24 + charge * 60) / glow.Width, SpriteEffects.None, 0);
        return false;
    }

    private void TrySnipe()
    {
        if (++snipeTimer < 150)
            return;
        snipeTimer = 0;
        for (int step = 0; step < Main.maxPlayers; step++)
        {
            int slot = (nextSnipeSlot + step) % Main.maxPlayers;
            Player player = Main.player[slot];
            if (!Available(player) || player.Center.Y <= EngagementY)
                continue;

            nextSnipeSlot = (slot + 1) % Main.maxPlayers;
            Vector2 direction = Vector2.UnitY.RotatedByRandom(MathHelper.ToRadians(25));
            Projectile.NewProjectile(NPC.GetSource_FromAI(), player.Center, direction,
                ModContent.ProjectileType<OrbitalSnipe>(), 50, 0, Main.myPlayer, NPC.whoAmI, slot);
            break;
        }
    }

    public override void OnKill()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.ModProjectile is SatelliteBeam && shot.ai[0] == NPC.whoAmI)
                shot.Kill();
        ShatteredFirmamentSystem.DefeatSatellite();
    }
}
