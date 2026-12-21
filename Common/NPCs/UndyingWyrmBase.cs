using System;
using System.IO;
using FracturedRefrain.Common.Systems;
using FracturedRefrain.Content.Items.Consumables;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.NPCs;

public abstract class UndyingWyrmBase : ModNPC
{
    internal abstract int Slot { get; }
    internal int BattleId;
    internal bool SuppressLoot, Aiming, Charging;
    internal Vector2 LockedPos, AuxiliaryPos;
    private int downMask, casketTimer, shieldHp, shieldTime;
    private int attackEpoch, attackTimer, lockedTargetPlayer;
    private WyrmAttack attack;
    private Vector2 lockedAnchorPos;
    private float wingPhase, headAngle;
    private readonly Vector2[] tail = new Vector2[6];
    private bool Down => (downMask & (1 << Slot)) != 0;
    private const int MaxWard = 8500;
    private const int WardDuration = 480;
    private const string Victory = "Mods.FracturedRefrain.Common.UndyingWyrms.Victory";

    public override void SetStaticDefaults()
    {
        NPCID.Sets.MustAlwaysDraw[Type] = true;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = 88;
        NPC.height = 72;
        (NPC.lifeMax, NPC.damage, NPC.defense) = Slot switch
        {
            0 => (58000, 68, 38),
            1 => (54000, 62, 34),
            _ => (48000, 54, 28)
        };
        NPC.value = Item.buyPrice(gold: 25);
        NPC.knockBackResist = 0;
        NPC.aiStyle = -1;
        NPC.boss = NPC.noGravity = NPC.noTileCollide = NPC.lavaImmune = NPC.netAlways = true;
        NPC.dontTakeDamage = true; // Open the fight after all three slots are registered.
        NPC.HitSound = SoundID.NPCHit2;
        NPC.DeathSound = SoundID.NPCDeath14;
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment) =>
        NPC.lifeMax = (int)(NPC.lifeMax * .72f * balance * bossAdjustment);

    public override bool CheckActive() => false;
    public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => Down ? false : null;

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (BattleId == 0)
                UndyingWyrmsWorldSystem.Current.Awaken(this);
            if (!NPC.active)
                return;
            if (shieldTime > 0)
                shieldHp = Math.Min(shieldHp, MaxWard * --shieldTime / WardDuration);
            wingPhase = (wingPhase + (Charging ? .06f : .115f)) % MathHelper.TwoPi;
        }
        if (Main.netMode != NetmodeID.Server)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                wingPhase += Charging ? .06f : .115f;
            Animate();
        }
    }

    internal void ResetPose() => Aiming = Charging = false;

    internal void Glide(Vector2 to, float maxSpeed = 24)
    {
        Vector2 delta = to - NPC.Center;
        if (delta.LengthSquared() > 1250 * 1250)
        {
            maxSpeed = 52;
            NPC.damage = 0;
        }
        NPC.velocity = Vector2.Lerp(NPC.velocity, WyrmArt.Limit(delta * .095f, maxSpeed), .21f);
    }

    internal void ClearWard() => shieldHp = shieldTime = 0;

    internal void RefreshWard()
    {
        if (Slot == 2 || downMask != 0 || NPC.dontTakeDamage || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        shieldHp = MaxWard;
        shieldTime = WardDuration;
        NPC.netUpdate = true;
    }

    public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
    {
        modifiers.FinalDamage *= downMask switch
        {
            0 => Slot == 2 ? 1f : .68f,
            1 or 2 or 4 => 1.25f,
            _ => 1.40f
        };
    }

    public override void HitEffect(NPC.HitInfo hit)
    {
        // Network strikes contain finalized damage. HitEffect runs after subtraction, before checkDead.
        if (shieldHp > 0 && !hit.InstantKill && !NPC.dontTakeDamage && Main.netMode != NetmodeID.MultiplayerClient)
        {
            int absorbed = Math.Min(hit.Damage, shieldHp);
            NPC.life = Math.Min(NPC.lifeMax, NPC.life + absorbed);
            shieldHp -= absorbed;
            NPC.netUpdate = true;
        }
    }

    public override bool CheckDead()
    {
        var world = UndyingWyrmsWorldSystem.Current;
        if (Main.netMode != NetmodeID.MultiplayerClient && world.IsFinisher(this))
            return true;
        world.RegisterPendingDown(this);
        NPC.life = 1;
        NPC.damage = 0;
        NPC.dontTakeDamage = NPC.netUpdate = true;
        return false;
    }

    public override bool PreKill() => UndyingWyrmsWorldSystem.Current.IsFinisher(this);
    public override void OnKill() => UndyingWyrmsWorldSystem.RecordKill();
    public override void BossLoot(ref int potionType) => potionType = ItemID.SuperHealingPotion;

    public override bool ModifyDeathMessage(ref NetworkText customText, ref Color color)
    {
        if (Language.Exists(Victory))
            customText = NetworkText.FromKey(Victory);
        return true;
    }

    public override void ModifyNPCLoot(NPCLoot npcLoot)
    {
        if (Slot != 0)
            return;
        npcLoot.Add(ItemDropRule.BossBag(ModContent.ItemType<UndyingWyrmsBag>()));
        var classic = new LeadingConditionRule(new Conditions.NotExpert());
        foreach (var reward in UndyingWyrmsBag.Rewards())
            classic.OnSuccess(reward);
        npcLoot.Add(classic);
    }

    internal void Snapshot(int mask, int time, WyrmAttack id, int timer, int epoch, int target, Vector2 anchor)
    {
        int old = downMask;
        downMask = mask;
        casketTimer = time;
        attack = id;
        attackTimer = timer;
        attackEpoch = epoch;
        lockedTargetPlayer = target;
        lockedAnchorPos = anchor;
        NPC.dontTakeDamage = Down;
        if (Down)
            NPC.life = 1;
        if (Main.netMode != NetmodeID.Server)
            TransitionFx(old);
    }

    public override void SendExtraAI(BinaryWriter w)
    {
        w.Write(BattleId);
        w.Write((byte)downMask);
        w.Write((ushort)casketTimer);
        w.Write((ushort)shieldHp);
        w.Write((byte)attack);
        w.Write((ushort)attackTimer);
        w.Write(attackEpoch);
        w.Write((byte)lockedTargetPlayer);
        w.WriteVector2(lockedAnchorPos);
        w.WriteVector2(LockedPos);
        w.WriteVector2(AuxiliaryPos);
        w.Write(wingPhase);
        w.Write(Aiming);
        w.Write(Charging);
        w.Write(NPC.damage);
        w.Write(NPC.dontTakeDamage);
    }

    public override void ReceiveExtraAI(BinaryReader r)
    {
        int old = downMask;
        BattleId = r.ReadInt32();
        downMask = r.ReadByte();
        casketTimer = r.ReadUInt16();
        shieldHp = r.ReadUInt16();
        attack = (WyrmAttack)r.ReadByte();
        attackTimer = r.ReadUInt16();
        attackEpoch = r.ReadInt32();
        lockedTargetPlayer = r.ReadByte();
        lockedAnchorPos = r.ReadVector2();
        LockedPos = r.ReadVector2();
        AuxiliaryPos = r.ReadVector2();
        wingPhase = r.ReadSingle();
        Aiming = r.ReadBoolean();
        Charging = r.ReadBoolean();
        NPC.damage = r.ReadInt32();
        NPC.dontTakeDamage = r.ReadBoolean();
        if (Main.netMode != NetmodeID.Server)
            TransitionFx(old);
    }

    private void TransitionFx(int previous)
    {
        if (((previous ^ downMask) & (1 << Slot)) == 0 || !NPC.active)
            return;
        SoundEngine.PlaySound(Down ? SoundID.Shatter : SoundID.Roar, NPC.Center);
        WyrmArt.Burst(NPC.Center, WyrmArt.Soul(Slot), 32);
    }

    private void Animate()
    {
        Vector2 face = Charging ? NPC.velocity : Aiming ? LockedPos - AuxiliaryPos :
            NPC.HasValidTarget ? Main.player[NPC.target].Center - NPC.Center : Vector2.UnitX;
        headAngle = headAngle.AngleTowards(face.ToRotation(), Charging ? .38f : .13f);
        Vector2 joint = NPC.Center;
        for (int i = 0; i < tail.Length; i++)
        {
            Vector2 drift = -headAngle.ToRotationVector2().RotatedBy(.25f * MathF.Sin(wingPhase - i * .6f));
            Vector2 link = tail[i] - joint;
            if (link.LengthSquared() > 180 * 180)
                link = drift;
            Vector2 direction = Vector2.Lerp(link.SafeNormalize(drift), drift, .24f).SafeNormalize(drift);
            tail[i] = joint += direction * (19 - i * 1.3f);
        }
        Lighting.AddLight(NPC.Center, WyrmArt.Soul(Slot).ToVector3() * (Down ? .5f : .85f));
        if (Down && casketTimer <= 300)
        {
            int beat = 10 + casketTimer / 15;
            if (NPC.localAI[0]-- <= 0)
            {
                SoundEngine.PlaySound(SoundID.Item4 with { Volume = .55f, Pitch = .2f }, NPC.Center);
                NPC.localAI[0] = beat;
            }
        }
    }

    private void DrawLinks(SpriteBatch batch)
    {
        UndyingWyrmBase b = null, c = null;
        foreach (NPC n in Main.ActiveNPCs)
            if (n.ModNPC is UndyingWyrmBase d && d.BattleId == BattleId)
            {
                if (d.Slot == 1) b = d;
                if (d.Slot == 2) c = d;
            }
        if (b == null || c == null)
            return;
        Link(this, b);
        Link(b, c);
        Link(c, this);

        void Link(UndyingWyrmBase from, UndyingWyrmBase to)
        {
            if (from.Down && to.Down)
                return;
            if (from.Down)
                (from, to) = (to, from);
            Vector2 a = from.NPC.Center, z = to.NPC.Center;
            bool urgent = to.Down && to.casketTimer <= 300;
            Color color = WyrmArt.Soul(to.Slot);
            float phase = Main.GlobalTimeWrappedHourly * (urgent ? 2.8f : .9f);
            if (urgent)
                color = Color.Lerp(color, Color.White, .5f + .5f * MathF.Sin(phase * 7));
            WyrmArt.Line(batch, a, z, color * (to.Down ? .42f : .22f), 2);
            for (int i = 0; i < 7; i++)
            {
                float f = (phase * .4f + i / 7f) % 1;
                Vector2 at = Vector2.Lerp(a, z, f);
                WyrmArt.Line(batch, at, Vector2.Lerp(a, z, Math.Min(1, f + .017f)), color * .6f, 4);
                if (to.Down)
                    WyrmArt.Part(batch, "WyrmSoulCore", at, color, phase, 12);
            }
        }
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        if (Slot == 0)
            DrawLinks(batch);
        Vector2 center = NPC.Center;
        Color soul = WyrmArt.Soul(Slot);
        float wave = MathF.Sin(wingPhase);
        if (Down)
        {
            float charge = 1 - casketTimer / (float)UndyingWyrmsWorldSystem.CasketDuration;
            float pulse = MathF.Sin(Main.GlobalTimeWrappedHourly * (casketTimer <= 300 ? 18 : 6));
            Color hot = Color.Lerp(soul, Color.White, casketTimer <= 300 ? .5f + pulse * .5f : .2f);
            WyrmArt.Part(batch, "WyrmCasket", center, Color.White, wingPhase * .25f, 76);
            WyrmArt.Part(batch, "WyrmSoulCore", center, hot, -wingPhase, 22 + charge * 20 + pulse * 6);
            WyrmArt.Arc(batch, center, 48, Color.Black * .6f, 7);
            WyrmArt.Arc(batch, center, 48, hot, 4, -MathHelper.PiOver2, charge * MathHelper.TwoPi);
            return false;
        }

        if (Aiming)
        {
            Color aim = Color.Lerp(soul, Color.White, .3f);
            WyrmArt.Dashes(batch, AuxiliaryPos, LockedPos, aim, 3);
            Vector2 edge = (LockedPos - AuxiliaryPos).SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2) * 36;
            for (int i = -1; i <= 1; i += 2)
                WyrmArt.Line(batch, AuxiliaryPos + edge * i, LockedPos + edge * i, aim * .65f, 2);
        }

        float sign = MathF.Cos(headAngle) < 0 ? -1 : 1;
        bool flip = sign < 0;
        float tilt = MathHelper.Clamp(NPC.velocity.Y * .018f, -.4f, .4f) * sign;
        Color bone = Color.Lerp(drawColor, Color.White, .72f);
        float flap = Charging ? .32f : .78f + wave * .22f;
        bool wingFlip = !flip;
        Vector2 farShoulder = center + new Vector2(sign * 4, -16);
        Vector2 nearShoulder = center + new Vector2(-sign * 10, -12);
        WyrmArt.Wing(batch, Name + "Wing", farShoulder, bone * .62f,
            tilt + sign * (.18f - .32f * wave), 132, wingFlip, flap);
        Vector2 prev = center;
        for (int i = 0; i < tail.Length; i++)
        {
            WyrmArt.Part(batch, "WyrmVertebra", tail[i], bone, (prev - tail[i]).ToRotation(), 25 - i * 2);
            prev = tail[i];
        }
        Vector2 tip = (tail[^1] - tail[^2]).SafeNormalize(-Vector2.UnitX);
        WyrmArt.Part(batch, Name + "Tail", prev + tip * 14, bone, tip.ToRotation(), 43);
        WyrmArt.Part(batch, Name + "Ribcage", center, bone, tilt, downMask == 0 ? 86 : 97, flip);
        Vector2 forward = headAngle.ToRotationVector2();
        Vector2 jaw = center + forward * 39;
        for (int j = 1; j <= 3; j++)
        {
            Vector2 neck = Vector2.Lerp(center, jaw, j * .25f) - Vector2.UnitY * (8 + 3 * wave) * MathF.Sin(j * MathHelper.PiOver4);
            WyrmArt.Part(batch, "WyrmVertebra", neck, bone, headAngle, 20);
        }
        if (Charging || Aiming)
            jaw += Vector2.UnitY * MathF.Sin(wingPhase * 8) * 2;
        WyrmArt.Part(batch, Name, jaw, bone, headAngle + (flip ? MathHelper.Pi : 0), Charging || Aiming ? 73 : 64, flip);
        WyrmArt.Wing(batch, Name + "Wing", nearShoulder, bone,
            tilt - sign * (.12f + .34f * wave), 148, wingFlip, flap);
        WyrmArt.Part(batch, "WyrmSoulCore", center, downMask == 0 ? soul * .68f : Color.Lerp(soul, Color.White, .28f),
            wingPhase, (downMask == 0 ? 21 : 39) + wave * 3);
        if (shieldHp > 0)
            WyrmArt.Arc(batch, center, 55 + wave * 3, Color.Lavender * .82f, 4, wingPhase, MathHelper.TwoPi * shieldHp / MaxWard);
        return false;
    }
}

internal static class WyrmArt
{
    private const string Path = "FracturedRefrain/Content/NPCs/Bosses/UndyingWyrms/";
    internal static Color Soul(int i) => i switch
    {
        0 => new Color(255, 68, 55),
        1 => new Color(93, 255, 132),
        _ => new Color(201, 114, 255)
    };

    internal static Vector2 Limit(Vector2 v, float max) =>
        v.LengthSquared() > max * max ? Vector2.Normalize(v) * max : v;

    internal static void Burst(Vector2 at, Color tint, int count = 14)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        for (int i = 0; i < count; i++)
            Dust.NewDustPerfect(at, DustID.TintableDustLighted, Main.rand.NextVector2CircularEdge(5, 5),
                60, tint, 1.4f).noGravity = true;
    }

    internal static void Part(SpriteBatch batch, string name, Vector2 at, Color color, float rotation, float width,
        bool flip = false, float stretch = 1)
    {
        var tex = ModContent.Request<Texture2D>(Path + name).Value;
        batch.Draw(tex, at - Main.screenPosition, null, color, rotation, tex.Size() * .5f,
            new Vector2(1, stretch) * (width / tex.Width), flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    internal static void Wing(SpriteBatch batch, string name, Vector2 shoulder, Color color, float rotation, float width,
        bool flip, float stretch = 1)
    {
        var tex = ModContent.Request<Texture2D>(Path + name).Value;
        Vector2 origin = new(tex.Width * (flip ? .82f : .18f), tex.Height * .82f);
        batch.Draw(tex, shoulder - Main.screenPosition, null, color, rotation, origin,
            new Vector2(1, stretch) * (width / tex.Width), flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    internal static void Line(SpriteBatch batch, Vector2 a, Vector2 b, Color tint, float thickness)
    {
        Vector2 delta = b - a;
        batch.Draw(TextureAssets.MagicPixel.Value, a - Main.screenPosition, new Rectangle(0, 0, 1, 1),
            tint, delta.ToRotation(), new Vector2(0, .5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0);
    }

    internal static void Dashes(SpriteBatch batch, Vector2 a, Vector2 b, Color tint, float width)
    {
        float len = Vector2.Distance(a, b);
        Vector2 dir = (b - a).SafeNormalize(Vector2.UnitX);
        for (float i = 0; i < len; i += 24)
            Line(batch, a + dir * i, a + dir * Math.Min(i + 15, len), tint, width);
    }

    internal static void Arc(SpriteBatch batch, Vector2 at, float radius, Color tint, float thickness,
        float start = 0, float sweep = MathHelper.TwoPi)
    {
        int count = Math.Max(12, (int)(sweep * MathF.Sqrt(radius)));
        Vector2 last = at + start.ToRotationVector2() * radius;
        for (int i = 1; i <= count; i++)
        {
            Vector2 next = at + (start + sweep * i / count).ToRotationVector2() * radius;
            Line(batch, last, next, tint, thickness);
            last = next;
        }
    }

    internal static bool Band(Rectangle target, Vector2 center, float radius, float width)
    {
        Vector2 nearest = Vector2.Clamp(center, target.TopLeft(), target.BottomRight());
        Vector2 far = Vector2.Max(center - target.TopLeft(), target.BottomRight() - center);
        float min = Math.Max(0, radius - width * .5f);
        float max = radius + width * .5f;
        return Vector2.DistanceSquared(nearest, center) <= max * max && far.LengthSquared() >= min * min;
    }
}

// Only the director and its server-owned projectiles can issue hostile shots.
// timeLeft is also the prediction clock for telegraphs between network snapshots.
public abstract class WyrmHazard : ModProjectile
{
    private int lifetime;
    protected int Age { get; private set; }
    protected abstract int Duration { get; }
    protected virtual int Size => 18;
    protected virtual bool Stationary => false;
    protected virtual bool Dangerous => true;
    public override bool ShouldUpdatePosition() => !Stationary;
    public override bool? CanDamage() => Dangerous ? null : false;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = Size;
        Projectile.hostile = true;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
    }

    public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
    {
        lifetime = Projectile.timeLeft = Duration;
        Age = 0;
    }

    public override bool PreAI()
    {
        Age = Math.Max(0, lifetime - Projectile.timeLeft);
        return true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((ushort)lifetime);
        writer.Write((ushort)Projectile.timeLeft);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        lifetime = reader.ReadUInt16();
        Projectile.timeLeft = reader.ReadUInt16();
        Age = Math.Max(0, lifetime - Projectile.timeLeft);
    }

    protected void Trail(int slot)
    {
        if (Main.netMode == NetmodeID.Server)
            return;
        Color color = WyrmArt.Soul(slot);
        Lighting.AddLight(Projectile.Center, color.ToVector3() * .55f);
        Dust.NewDustPerfect(Projectile.Center, DustID.TintableDustLighted, -Projectile.velocity * .08f,
            80, color, 1.1f).noGravity = true;
    }
}
