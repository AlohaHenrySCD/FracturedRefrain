using System.IO;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles;

public sealed class StitchedKalton : PlayerKalton
{
    private byte targetSlot;
    private bool slotChanged;
    private uint protectedUntil;
    private ushort breaks;
    private bool breakPending;
    private float previousDurability, previousSpin;

    protected override float DetectRange => 960f;
    protected override StarryEncorePlayer State(Player owner) => owner.GetModPlayer<StitchedStarlightPlayer>();

    public override void SetDefaults()
    {
        base.SetDefaults();
        Projectile.localNPCHitCooldown = 8;
        Projectile.minion = true;
        Projectile.ContinuouslyUpdateDamageStats = true;
        Projectile.minionSlots = 1f;
        Projectile.DamageType = DamageClass.Summon;
    }

    public override bool MinionContactDamage() => true;

    public override void OnSpawn(IEntitySource source)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        Player owner = Main.player[Projectile.owner];
        Projectile.originalDamage = NightWatchRules.KaltonDamage;
        Projectile.damage = (int)owner.GetTotalDamage(DamageClass.Summon).ApplyTo(NightWatchRules.KaltonDamage);
        // NewProjectile has already inserted this companion into ActiveProjectiles.
        Projectile.minionSlots = 0;
        SetSlot(owner.GetModPlayer<StitchedStarlightPlayer>().HasFreeSlot());
    }

    internal void SetSlot(bool paid)
    {
        Projectile.minionSlots = paid ? 1 : 0;
        slotChanged = Projectile.netUpdate = true;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (State(Main.player[Projectile.owner]).HasActiveDomain())
            modifiers.SourceDamage *= NightWatchRules.EncoreMultiplier;
    }

    internal void Detonate()
    {
        if (NightWatchRules.Remaining(protectedUntil, Main.GameUpdateCount) > 0 || Projectile.ai[1] <= 0 || Projectile.owner != Main.myPlayer)
            return;

        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<StitchedStardust>(), Projectile.damage * 6, 7f, Projectile.owner, 260f, 1f);
        if (!TryRevive())
        {
            Projectile.Kill();
            return;
        }

        Projectile.ai[0] = 0;
        Projectile.ai[1] = State(Main.player[Projectile.owner]).Durability;
        Projectile.ai[2] = 24;
        Projectile.velocity = Vector2.Zero;
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        if ((uint)Projectile.owner >= Main.maxPlayers || !Projectile.TryGetOwner(out Player owner) || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.owner == Main.myPlayer)
        {
            // Player damage and right-click resets may occur before Projectile.Update clears netUpdate.
            if (slotChanged || breakPending || previousDurability != Projectile.ai[1] || previousSpin < Projectile.ai[2])
                Projectile.netUpdate = true;
            slotChanged = breakPending = false;
        }
        base.AI();
        previousDurability = Projectile.ai[1];
        previousSpin = Projectile.ai[2];
    }

    protected override NPC FindBestTarget(Vector2 ownerCenter)
    {
        if (Projectile.owner != Main.myPlayer)
        {
            int index = targetSlot - 1;
            return (uint)index < Main.maxNPCs && Main.npc[index].active ? Main.npc[index] : null;
        }

        NPC target = base.FindBestTarget(ownerCenter);
        byte next = target == null ? (byte)0 : (byte)(target.whoAmI + 1);
        if (next != targetSlot)
        {
            targetSlot = next;
            Projectile.netUpdate = true;
        }
        return target;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        base.OnHitNPC(target, hit, damageDone);
        if (Projectile.owner == Main.myPlayer)
        {
            target.GetGlobalNPC<NightWatchMark>().Refresh();
            Projectile.netUpdate = true;
        }
    }

    // A stable roll per break, keyed to this world and companion. No client RNG.
    internal bool TryRevive()
    {
        breaks++;
        breakPending = true;
        if (!NightWatchRules.Revives(NightWatchRolls.Seed, Projectile.owner, Projectile.identity, breaks))
            return false;
        protectedUntil = unchecked(Main.GameUpdateCount + NightWatchRules.Protection);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.owner == Main.myPlayer)
            return base.PreDraw(ref lightColor);

        var texture = Terraria.GameContent.TextureAssets.Projectile[Type].Value;
        Rectangle frame = texture.Frame(1, Main.projFrames[Type], 0, Projectile.frame);
        Main.EntitySpriteDraw(texture, Projectile.Center - Main.screenPosition, frame, Color.White * .48f,
            Projectile.rotation, frame.Size() / 2, Projectile.scale, Projectile.spriteDirection == -1 ?
                Microsoft.Xna.Framework.Graphics.SpriteEffects.FlipHorizontally : 0);
        return false;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(targetSlot);
        writer.Write(breaks);
        writer.Write(NightWatchRules.Remaining(protectedUntil, Main.GameUpdateCount));
        writer.Write(Projectile.minionSlots > 0);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        targetSlot = reader.ReadByte();
        breaks = reader.ReadUInt16();
        protectedUntil = unchecked(Main.GameUpdateCount + reader.ReadByte());
        Projectile.minionSlots = reader.ReadBoolean() ? 1 : 0;
    }
}
