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
    internal static int OrbitY => (FirmamentTerrain.SkyTop + 51) * 16;
    internal const int HullHeight = 208;
    internal static int EngagementY => (FirmamentTerrain.SkyTop + 170) * 16;
    internal static bool InCombatBand(Player player) =>
        player.Center.Y >= FirmamentTerrain.SkyTop * 16 && player.Center.Y <= EngagementY;
    private const int Edge = 41 * 16 + 320;
    private enum Phase { Approach, Volley, Sweep, Align, Cannon, Cooldown }
    private Phase State => (Phase)NPC.ai[1];
    private int Tick => (int)NPC.ai[0];
    // Texture coordinates share the draw origin.
    private static readonly Vector2 Origin = new(320, 190);
    private Vector2 Mount(float x, float y) => NPC.Center + ((new Vector2(x, y) - Origin) * NPC.scale).RotatedBy(NPC.rotation);
    private const int Blade = 0, Rifle = 1, Cannon = 2, Heavy = 3, Pod = 4;
    private readonly record struct Weapon(string Texture, Vector2 Pivot, Vector2 Muzzle, Vector2 Crop, float Limit)
    {
        public Vector2 Axis => Muzzle - Pivot;
    }

    private static readonly Weapon[] Weapons =
    [
        new("_Blade", new(90, 74), new(104, 282), new(10, 64), 30),
        new("_Sniper", new(194, 74), new(223, 310), new(130, 64), 24),
        new("_MainCannon", new(320, 84), new(320, 298), new(250, 74), 30),
        new("_HeavyCannon", new(446, 74), new(414, 296), new(390, 64), 28),
        new("_PlasmaPod", new(550, 74), new(536, 187), new(510, 64), 30)
    ];

    // Joint limits and clearance calculations use degrees. World rotations use radians.
    private readonly float[] localAngle = new float[Weapons.Length];
    private float orbitalAim;
    private byte orbitalTicks;
    private Vector2 Joint(int i) => Mount(Weapons[i].Pivot.X, Weapons[i].Pivot.Y);
    private float Rotation(int i) => NPC.rotation + MathHelper.ToRadians(localAngle[i]);
    private Vector2 WeaponDir(int i) => Weapons[i].Axis.SafeNormalize(Vector2.UnitY).RotatedBy(Rotation(i));
    private Vector2 WeaponTip(int i) => Joint(i) + (Weapons[i].Axis * NPC.scale).RotatedBy(Rotation(i));
    private Vector2 ScytheBlade => WeaponTip(Blade);
    private Vector2 SniperMuzzle => WeaponTip(Rifle);
    private Vector2 MainCannon => WeaponTip(Cannon);
    private Vector2 HeavyCannon => WeaponTip(Heavy);
    private Vector2 PlasmaPod => WeaponTip(Pod);

    private Vector2 sniperLock;
    private bool Aiming => RifleBusy && Tick is not (54 or 90);
    private bool broken, cannonDue, showedBreak;
    private byte bobTick;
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
        NPC.width = 576;
        NPC.height = HullHeight;
        NPC.aiStyle = -1;
        NPC.boss = NPC.netAlways = NPC.noGravity = NPC.noTileCollide = true;
        NPC.lifeMax = 4500;
        NPC.defense = 1400;
        NPC.damage = 0;
        NPC.knockBackResist = 0;
        NPC.HitSound = SoundID.NPCHit4;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        NPC.lifeMax = (int)MathF.Round(NPC.lifeMax * balance);
        NPC.defense = 1400;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers) =>
        modifiers.FinalDamage *= broken || NPC.life * 2 <= NPC.lifeMax ? 0.85f : 0.55f;

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(broken);
        writer.Write(cannonDue);
        writer.WriteVector2(sniperLock);
        writer.Write(bobTick);
        foreach (float angle in localAngle)
            writer.Write(angle);
        writer.Write(orbitalAim);
        writer.Write(orbitalTicks);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        broken = reader.ReadBoolean();
        cannonDue = reader.ReadBoolean();
        sniperLock = reader.ReadVector2();
        bobTick = reader.ReadByte();
        for (int i = 0; i < localAngle.Length; i++)
            localAngle[i] = reader.ReadSingle();
        orbitalAim = reader.ReadSingle();
        orbitalTicks = reader.ReadByte();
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
            FlyTo(FirmamentTerrain.LandingX * 16 + 720 * MathF.Sin(phase));
        }
        else
            Fight(Main.player[(int)NPC.ai[2] - 1]);

        NPC.velocity.X = MathHelper.Clamp(NPC.velocity.X, Edge - NPC.Center.X, Main.maxTilesX * 16 - Edge - NPC.Center.X);
        // Keep the bob phase in sync even when a client joins mid-fight.
        if (++bobTick == 240)
            bobTick = 0;
        float bob = State is Phase.Align or Phase.Cannon ? 0 : 12 * MathF.Sin(bobTick * MathHelper.TwoPi / 240);
        NPC.velocity.Y = State is Phase.Cannon or Phase.Cooldown ? 0 : MathHelper.Clamp(OrbitY + bob - NPC.Center.Y, -0.6f, 0.6f);
        NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.0015f, -0.036f, 0.036f);
        if (State == Phase.Volley && Tick is 34 or 70 && Main.netMode != NetmodeID.MultiplayerClient)
        {
            sniperLock = Main.player[(int)NPC.ai[2] - 1].Center;
            NPC.netUpdate = true;
        }
        TurnWeapons();
        if (State == Phase.Volley)
            Volley(Main.player[(int)NPC.ai[2] - 1]);
        else if (State == Phase.Sweep)
            Sweep();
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
        float hover = BoundX(target.Center.X + side * 380);
        switch (State)
        {
            case Phase.Approach:
                FlyTo(hover);
                if (Tick >= 24 && Math.Abs(hover - NPC.Center.X) < 140)
                    Enter(Phase.Volley);
                break;
            case Phase.Volley:
                FlyTo(hover);
                if (Tick >= 105)
                    Enter(Phase.Sweep);
                break;
            case Phase.Sweep:
                NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, -side * 22, 0.22f);
                if (Tick >= 42 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.ai[3] = -side;
                    bool fire = broken || cannonDue;
                    cannonDue = !fire;
                    Enter(fire ? Phase.Align : Phase.Approach);
                }
                break;
            case Phase.Align:
                float above = BoundX(target.Center.X);
                FlyTo(above);
                if (Tick >= 24 && Math.Abs(above - NPC.Center.X) < 120 && Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.velocity = Vector2.Zero;
                    NPC.rotation = 0;
                    TurnWeapons(lockCannon: true);
                    Vector2 direction = Weapons[Cannon].Axis.SafeNormalize(Vector2.UnitY).RotatedBy(Rotation(Cannon));
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), MainCannon, direction,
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
                NPC.velocity.X = 0;
                if (Tick >= 60)
                    Enter(Phase.Approach);
                break;
        }
    }

    private static float BoundX(float x) => MathHelper.Clamp(x, Edge, Main.maxTilesX * 16 - Edge);

    private void FlyTo(float x)
    {
        float desired = MathHelper.Clamp((x - NPC.Center.X) * 0.08f, -24, 24);
        NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, desired, 0.16f);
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
            if (Available(current) && InCombatBand(current))
                return;
        }

        int next = 0;
        float nearest = float.MaxValue;
        foreach (Player player in Main.ActivePlayers)
        {
            if (!Available(player) || !InCombatBand(player))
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

    private float Aim(int i, Vector2 direction)
    {
        Weapon weapon = Weapons[i];
        float radians = MathHelper.WrapAngle(direction.ToRotation() - NPC.rotation - weapon.Axis.ToRotation());
        return Math.Clamp(MathHelper.ToDegrees(radians), -weapon.Limit, weapon.Limit);
    }

    private float BladeAngle => -0.32f + NPC.ai[3] * (Tick - 20) * 0.014f;
    private float PodAngle => 0.32f + NPC.ai[3] * (Tick - 20) * 0.022f;
    private bool RifleBusy => State == Phase.Volley && Tick is >= 34 and <= 54 or >= 70 and <= 90;

    internal void AimOrbital(Vector2 target)
    {
        orbitalAim = Math.Clamp(Aim(Rifle, target - Joint(Rifle)), -8, 8);
        orbitalTicks = 12;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            NPC.netUpdate = true;
    }

    private void TurnWeapons(bool lockCannon = false)
    {
        Span<float> aim = stackalloc float[Weapons.Length];
        aim.Clear();
        if (orbitalTicks > 0)
        {
            if (!lockCannon)
                orbitalTicks--;
            aim[Rifle] = orbitalAim;
        }
        if (State == Phase.Volley)
        {
            Player target = Main.player[(int)NPC.ai[2] - 1];
            if (Tick <= 81)
                aim[Heavy] = Aim(Heavy, target.Center + target.velocity * 9 - Joint(Heavy));
            if (RifleBusy)
                aim[Rifle] = Aim(Rifle, sniperLock - Joint(Rifle));
        }
        if (State == Phase.Sweep)
        {
            aim[Blade] = Aim(Blade, Vector2.UnitY.RotatedBy(BladeAngle));
            aim[Pod] = Aim(Pod, Vector2.UnitY.RotatedBy(PodAngle));
            // Fold the inner barrels inward to make room for the fan.
            if (orbitalTicks == 0)
                aim[Rifle] = Math.Clamp(aim[Blade], -10, 0);
            aim[Heavy] = Math.Clamp(aim[Pod], 0, 8);
        }

        // Linear bounds fitted to adjacent opaque silhouettes. Positive angles turn left.
        // Move idle neighbours aside, sharing available space when both guns converge.
        if (State == Phase.Align)
            aim[Cannon] = Aim(Cannon, Main.player[(int)NPC.ai[2] - 1].Center - Joint(Cannon));
        else if (State == Phase.Cannon)
            aim[Cannon] = localAngle[Cannon];
        else
        {
            float left = Math.Max(aim[Heavy] - 2.5f, (aim[Heavy] - 3) / 0.64f);
            float right = Math.Min((aim[Rifle] + 4.5f) / 0.95f, (aim[Rifle] + 3) / 0.8f);
            float center = left > right ? (left + right) / 2 : Math.Clamp(0f, left, right);
            aim[Cannon] = Math.Clamp(center, -Weapons[Cannon].Limit, Weapons[Cannon].Limit);
        }
        float main = aim[Cannon];
        aim[Rifle] = Math.Max(aim[Rifle], Math.Max(main * 0.95f - 4.5f, main * 0.8f - 3));
        aim[Heavy] = Math.Min(aim[Heavy], Math.Min(main + 2.5f, main * 0.64f + 3));
        aim[Blade] = Math.Max(aim[Blade], Math.Max(aim[Rifle] * 1.25f, aim[Rifle] * 0.65f - 3));
        aim[Pod] = Math.Min(aim[Pod], Math.Min(aim[Heavy] * 0.8f + 3, aim[Heavy] * 1.1f + 2));

        // Interpolate the whole pose together so intermediate angles obey the same bounds.
        for (int i = 0; i < aim.Length; i++)
            localAngle[i] = lockCannon ? aim[i] : MathHelper.Lerp(localAngle[i], aim[i], 0.35f);
    }

    private void Volley(Player target)
    {
        // SaucerLaser, DeathLaser and PhantasmalBolt update 2, 3 and 4 times per tick.
        if (Tick is >= 21 and <= 81 && (Tick - 21) % 12 == 0)
        {
            Vector2 aim = target.Center + target.velocity * 9 - HeavyCannon;
            Shoot(HeavyCannon, aim.SafeNormalize(Vector2.UnitY) * 10, ProjectileID.SaucerLaser, 30);
        }
        if (Tick is 54 or 90)
            Shoot(SniperMuzzle, (sniperLock - SniperMuzzle).SafeNormalize(Vector2.UnitY) * 10, ProjectileID.DeathLaser, 38);
    }

    private void Sweep()
    {
        if (Tick is 6 or 20 or 34)
            Shoot(ScytheBlade, WeaponDir(Blade) * 17, ModContent.ProjectileType<SatelliteBladeWave>(), 32);
        if (Tick is >= 4 and <= 36 && (Tick - 4) % 8 == 0)
            Shoot(PlasmaPod, WeaponDir(Pod) * 5, ProjectileID.PhantasmalBolt, 30);
    }

    private void Shoot(Vector2 muzzle, Vector2 velocity, int type, int damage)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), muzzle, velocity, type, damage, 0, Main.myPlayer);
        if (Main.netMode == NetmodeID.Server)
            return;
        bool sniper = type == ProjectileID.DeathLaser;
        if (type == ProjectileID.SaucerLaser || type == ModContent.ProjectileType<SatelliteBladeWave>())
            SoundEngine.PlaySound(type == ProjectileID.SaucerLaser ? SoundID.Item12 : SoundID.Item71, muzzle);
        for (int i = 0; i < 12; i++)
            Dust.NewDustPerfect(muzzle, sniper ? DustID.RedTorch : DustID.IceTorch,
                velocity.SafeNormalize(Vector2.UnitY).RotatedByRandom(0.8) * Main.rand.NextFloat(2, 9), Alpha: 68, Scale: 1.2f).noGravity = true;
    }

    internal void FlashSniper()
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < 20; i++)
            Dust.NewDustPerfect(SniperMuzzle, DustID.RedTorch, Main.rand.NextVector2Circular(5, 5), Alpha: 80, Scale: 1.4f).noGravity = true;
    }

    private void Effects()
    {
        if (Aiming)
            Dust.NewDustPerfect(SniperMuzzle, DustID.RedTorch, Vector2.Zero, Alpha: 72, Scale: 1.2f).noGravity = true;
        if (broken && !showedBreak)
        {
            showedBreak = true;
            SoundEngine.PlaySound(SoundID.NPCDeath14, NPC.Center);
            for (int i = 0; i < 80; i++)
                Dust.NewDustPerfect(Mount(320 + Main.rand.NextFloat(-61, 61), Main.rand.NextFloat(100, 280)), i % 2 == 0 ? DustID.Iron : DustID.Electric,
                    Main.rand.NextVector2Circular(9, 9), Scale: 1.5f);
        }
        if (broken && Main.rand.NextBool(2))
            Dust.NewDust(NPC.position, NPC.width, NPC.height, Main.rand.NextBool() ? DustID.Electric : DustID.Torch);
        if (State == Phase.Cooldown)
            for (int side = -1; side <= 1; side++)
            {
                Vector2 vent = side == 0 ? MainCannon : Mount(320 + side * 54, 204);
                Dust.NewDustPerfect(vent, DustID.Torch, Main.rand.NextVector2Circular(5, 5), Alpha: 72, Scale: 1.2f).noGravity = true;
                Dust.NewDustPerfect(vent, DustID.Smoke, new Vector2(side * 2, -3), Alpha: 88, Scale: 1.2f).noGravity = true;
            }
    }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Texture2D body = TextureAssets.Npc[Type].Value;
        Color metal = Color.Lerp(drawColor, Color.White, 0.55f);
        for (int i = 0; i < Weapons.Length; i++)
        {
            Weapon weapon = Weapons[i];
            Texture2D layer = ModContent.Request<Texture2D>(Texture + weapon.Texture).Value;
            spriteBatch.Draw(layer, Joint(i) - screenPos, null, metal, Rotation(i), weapon.Pivot - weapon.Crop,
                NPC.scale, SpriteEffects.None, 0);
        }
        spriteBatch.Draw(body, NPC.Center - screenPos, null, metal, NPC.rotation, Origin,
            NPC.scale, SpriteEffects.None, 0);
        float charge = State switch
        {
            Phase.Cannon => Math.Min(Tick / (float)SatelliteMainBeam.Charge, 1),
            Phase.Cooldown => Math.Max(0, 1 - Tick / 60f),
            _ => 0
        };
        Texture2D glow = TextureAssets.Extra[ExtrasID.ThePerfectGlow].Value;
        Color tint = State == Phase.Cooldown ? new Color(255, 100, 10, 0) : new Color(255, 12, 20, 0);
        spriteBatch.Draw(glow, MainCannon - screenPos, null, tint * ((broken ? 0.22f : 0.11f) + charge * 0.32f), 0,
            glow.Size() / 2, (96 + charge * 96) / glow.Width, SpriteEffects.None, 0);
        void Glow(Vector2 point, Color color, float size) =>
            spriteBatch.Draw(glow, point - screenPos, null, color * 0.36f, 0, glow.Size() / 2,
                size / glow.Width, SpriteEffects.None, 0);

        Color cyan = new(40, 240, 255, 0);
        if (State == Phase.Volley)
        {
            Glow(HeavyCannon, cyan, Tick <= 20 ? 20 + Tick * 4 : Math.Clamp(88 - (Tick - 81) * 5, 0, 88));
            if (Aiming)
            {
                Glow(SniperMuzzle, new Color(255, 12, 24, 0), 68);
                Vector2 aim = sniperLock - SniperMuzzle;
                spriteBatch.Draw(TextureAssets.MagicPixel.Value, SniperMuzzle - screenPos, new Rectangle(0, 0, 1, 1), Color.Red * 0.85f,
                    aim.ToRotation(), new Vector2(0, 0.5f), new Vector2(2400, 2), SpriteEffects.None, 0);
            }
        }
        if (State == Phase.Sweep)
        {
            Glow(ScytheBlade, cyan, 124);
            Glow(ScytheBlade, new Color(220, 255, 255, 0), 62);
            Glow(PlasmaPod, cyan, 84);
        }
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
