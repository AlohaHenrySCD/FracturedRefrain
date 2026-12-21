using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems.SkyAi;

public abstract class SkyAiProjectile : ModProjectile
{
    public abstract SkyAiKind Kind { get; }
    public virtual bool IgnorePlayerDefense => Kind == SkyAiKind.ChatGPT;
    public int BossSlot => (int)Projectile.ai[0];
    public int Age { get => (int)Projectile.ai[1]; protected set => Projectile.ai[1] = value; }
    public int Variant => (int)Projectile.ai[2];
    public int EncounterId { get; private set; }
    public int AttackSeq { get; private set; }
    public Vector2 Origin { get; protected set; }
    public Vector2 LockedVector { get; protected set; }
    public byte Target { get; protected set; } = 255;
    public SkyAiSession Session => SkyAiEncounterSystem.Get(Kind);
    protected virtual void OnSpawned(IEntitySource source, SkyAiSession session) { }
    protected virtual void WriteExtraProjectileAI(BinaryWriter writer) { }
    protected virtual void ReadExtraProjectileAI(BinaryReader reader) { }
    protected virtual bool AllowsHit(Player player) => true;

    public sealed override void OnSpawn(IEntitySource source)
    {
        if (Session is not { Valid: true, Fighting: true } s || s.BossSlot != BossSlot)
            return;
        EncounterId = s.Id;
        AttackSeq = s.AttackSeq;
        Origin = Projectile.Center;
        LockedVector = Projectile.velocity;
        Target = (byte)s.Target;
        OnSpawned(source, s);
    }

    public sealed override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(EncounterId);
        writer.Write(AttackSeq);
        writer.WriteVector2(Origin);
        writer.WriteVector2(LockedVector);
        writer.Write(Target);
        WriteExtraProjectileAI(writer);
    }

    public sealed override void ReceiveExtraAI(BinaryReader reader)
    {
        EncounterId = reader.ReadInt32();
        AttackSeq = reader.ReadInt32();
        Origin = reader.ReadVector2();
        LockedVector = reader.ReadVector2();
        Target = reader.ReadByte();
        ReadExtraProjectileAI(reader);
        if (AttackSeq <= 0 || !float.IsFinite(Origin.X) || !float.IsFinite(Origin.Y) ||
            !float.IsFinite(LockedVector.X) || !float.IsFinite(LockedVector.Y))
            EncounterId = 0;
    }

    private bool Valid => Session is { Valid: true, Fighting: true } s && s.Id == EncounterId &&
        s.BossSlot == BossSlot && Projectile.ai[0] == BossSlot && s.Inside(Projectile.Center) &&
        (!Projectile.friendly || SkyAiEncounterSystem.IsMember(Projectile.owner, Kind, EncounterId));

    public sealed override bool PreAI()
    {
        if (Valid)
            return true;
        Projectile.Kill();
        return false;
    }

    public sealed override bool CanHitPvp(Player target) => false;

    public sealed override bool? CanHitNPC(NPC target) =>
        Projectile.friendly && !Projectile.hostile && Valid && target == Session.Boss.NPC &&
        Session.Boss.Allows(Projectile.owner) ? null : false;

    public sealed override bool CanHitPlayer(Player target) => Projectile.hostile && !Projectile.friendly && Valid &&
        SkyAiEncounterSystem.IsMember(target.whoAmI, Kind, EncounterId) && Session.Inside(target.Center) && AllowsHit(target);
}

public sealed class SkyAiCommonPlayer : ModPlayer
{
    public override void ModifyHitByProjectile(Projectile proj, ref Player.HurtModifiers modifiers)
    {
        // HurtModifiers.GetDamage applies proportional armor penetration before Player.DefenseEffectiveness.
        // Leave the player's persistent stats and non-defense reductions untouched.
        if (proj.hostile && proj.ModProjectile is SkyAiProjectile { IgnorePlayerDefense: true } attack &&
            SkyAiEncounterSystem.IsMember(Player.whoAmI, attack.Kind, attack.EncounterId))
            modifiers.ScalingArmorPenetration += 1f;
    }

    public override void PlayerDisconnect()
    {
        if (Main.netMode == NetmodeID.Server)
            SkyAiEncounterSystem.Leave(Player);
        else if (Player.whoAmI == Main.myPlayer)
            SkyAiEncounterSystem.AbortLocal();
    }

    public override void UpdateDead()
    {
        if (Main.netMode != NetmodeID.Server && Player.whoAmI == Main.myPlayer)
            SkyAiEncounterSystem.AbortLocal();
    }
}
