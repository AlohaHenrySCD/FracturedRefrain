using System;
using System.IO;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Visuals;
using FracturedRefrain.Content.Items.Weapons;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedKalton : ModProjectile
{
    internal const int Count = 3;
    private const int EncoreDuration = 300;
    internal int Slot => (int)Projectile.ai[0];
    private int Target => (int)Projectile.ai[1] - 1;
    public int EncoreTicks => (int)Projectile.ai[2];

    private float progress;
    private byte orbitTick;

    public override void SetStaticDefaults() => Main.projFrames[Type] = 4;

    public override void SetDefaults()
    {
        Projectile.width = 36;
        Projectile.height = 32;
        Projectile.DamageType = DamageClass.Magic;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 1;
        Projectile.netImportant = true;
        Projectile.timeLeft = 60;
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Projectile.owner == Main.myPlayer && (uint)Slot < Count && Projectile.TryGetOwner(out Player owner))
            progress = owner.GetModPlayer<StitchedStarlightPlayer>().Restore(Slot, UseTime(owner));
    }

    private static int UseTime(Player owner) =>
        CombinedHooks.TotalUseTime(owner.HeldItem.useTime, owner, owner.HeldItem);

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(progress);
        writer.Write(orbitTick);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        progress = reader.ReadSingle();
        orbitTick = reader.ReadByte();
    }

    internal void Redeploy(Vector2 point)
    {
        Projectile.Center = point;
        Projectile.velocity = Vector2.Zero;
        Projectile.ai[1] = 0f;
        Projectile.ai[2] = EncoreDuration;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        bool mine = Projectile.owner == Main.myPlayer;
        if ((uint)Projectile.owner >= Main.maxPlayers || (uint)Slot >= Count ||
            !Projectile.TryGetOwner(out Player owner) || owner.dead ||
            (mine && owner.HeldItem.ModItem is not StitchedStarlightValise))
        {
            Projectile.Kill();
            return;
        }

        // Only the owner retires a Kalton on weapon change. Allow for late equipment packets.
        if (owner.HeldItem.ModItem is StitchedStarlightValise)
            Projectile.timeLeft = 60;

        bool encore = EncoreTicks > 0;
        if (mine)
        {
            if (EncoreTicks == EncoreDuration || EncoreTicks == 1)
                Projectile.netUpdate = true;
            AcquireTarget(owner);
            // Retain fractional work across attack-speed changes, bank at most one idle hit.
            progress = progress >= 1f ? 1f : progress + (encore ? 3f : 1f) / (3f * UseTime(owner));
            if (Target >= 0 && Ready)
            {
                Projectile.damage = owner.GetWeaponDamage(owner.HeldItem);
                Projectile.CritChance = owner.GetWeaponCrit(owner.HeldItem);
                Projectile.ArmorPenetration = owner.GetWeaponArmorPenetration(owner.HeldItem);
            }
        }

        if (encore)
            Projectile.ai[2]--;
        Fly(owner, encore);
        if (Main.netMode != NetmodeID.Server)
            Animate(encore);
    }

    private void AcquireTarget(Player owner)
    {
        if ((uint)Target < Main.maxNPCs && InRange(Main.npc[Target], owner))
            return;

        int best = -1;
        float nearest = 960f * 960f;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            float distance = Projectile.DistanceSQ(npc.Center);
            if (distance > nearest || !InRange(npc, owner))
                continue;
            nearest = distance;
            best = npc.whoAmI;
        }

        if (best != Target)
        {
            Projectile.ai[1] = best + 1;
            Projectile.netUpdate = true;
        }
    }

    private bool InRange(NPC npc, Player owner) =>
        npc.CanBeChasedBy(this) && npc.DistanceSQ(owner.Center) <= 1280f * 1280f &&
        npc.DistanceSQ(Projectile.Center) <= 960f * 960f;

    private void Fly(Player owner, bool encore)
    {
        orbitTick = (byte)((orbitTick + 1) % 120);
        float angle = MathHelper.TwoPi * (orbitTick / 120f + Slot / (float)Count);
        if ((uint)Target < Main.maxNPCs && Main.npc[Target].active)
        {
            NPC npc = Main.npc[Target];
            Vector2 weave = new(MathF.Cos(2f * angle), MathF.Sin(4f * angle));
            Vector2 offset = npc.Center + weave * 16f - Projectile.Center;
            float speed = Math.Min(offset.Length() * 0.3f, encore ? 24f : 20f);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, offset.SafeNormalize(Vector2.Zero) * speed, 0.22f);
            return;
        }

        float radius = 74f + 24f * MathF.Sin(angle);
        Vector2 patrol = owner.Center + new Vector2(radius * MathF.Cos(angle),
            radius * 0.55f * MathF.Sin(angle) - 14f - MathF.Abs(MathF.Sin(2f * angle)) * 18f);
        Vector2 delta = patrol - Projectile.Center;
        float distance = delta.Length();
        float returnSpeed = distance > 480f ? 24f : Math.Min(distance * 0.14f, 12.5f);
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, delta.SafeNormalize(Vector2.Zero) * returnSpeed, 0.2f);
    }

    private bool Ready => progress >= 1f - 0.00001f;
    public override bool? CanDamage() => Projectile.owner == Main.myPlayer && Ready && Target >= 0 ? null : false;
    public override bool? CanHitNPC(NPC target) => target.whoAmI == Target && Ready && target.CanBeChasedBy(this) ? null : false;
    public override bool CanHitPvp(Player target) => false;
    public override bool? CanCutTiles() => false;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (Projectile.owner != Main.myPlayer)
            return;
        progress = Math.Max(0f, progress - 1f);
        Projectile.netUpdate = true;
        StitchedStardust.Scatter(Projectile, target, hit.SourceDamage, 48, 15);
    }

    public override void OnKill(int timeLeft)
    {
        if (Projectile.owner == Main.myPlayer && (uint)Slot < Count && Projectile.TryGetOwner(out Player owner))
            owner.GetModPlayer<StitchedStarlightPlayer>().Stow(Slot, progress);
    }

    private void Animate(bool encore)
    {
        Projectile.frame = (encore ? 2 : 0) + orbitTick / (encore ? 3 : 6) % 2;
        if (MathF.Abs(Projectile.velocity.X) > 0.2f)
            Projectile.spriteDirection = Projectile.velocity.X > 0f ? -1 : 1;
        Projectile.rotation = MathHelper.Clamp(Projectile.velocity.X * 0.025f, -0.26f, 0.26f);
        Lighting.AddLight(Projectile.Center, 0.12f, 0.3f, 0.3f);
        if (encore && orbitTick % 5 == 0)
            Dust.NewDustPerfect(Projectile.Center, DustID.Enchanted_Gold, -Projectile.velocity * 0.2f,
                95, default, 0.85f).noGravity = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (EncoreTicks > 0 && ModVfxAssets.TryGet(ModVfxAssets.BloomCircle, out Texture2D bloom))
        {
            float strength = Projectile.owner == Main.myPlayer ? 0.38f : 0.14f;
            Main.EntitySpriteDraw(bloom, Projectile.Center - Main.screenPosition, null,
                new Color(255, 211, 122, 0) * strength, 0f, bloom.Size() / 2f, 0.27f, SpriteEffects.None);
        }
        lightColor = Color.Lerp(lightColor, Color.White, 0.45f);
        return true;
    }
}
