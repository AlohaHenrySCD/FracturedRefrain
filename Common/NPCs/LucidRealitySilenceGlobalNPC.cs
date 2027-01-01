using System;
using System.IO;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Common.Systems.SkyAi;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.NPCs;

/// <summary>
/// Tracks 1920s Reality Shutter silence, 1.8x vulnerability, true-damage armor bypass,
/// and 12-hit silver-halide develop damage on NPCs.
/// </summary>
public sealed class LucidRealitySilenceGlobalNPC : GlobalNPC
{
    [ThreadStatic]
    internal static bool InLucidTrueDamageStrike;

    public override bool InstancePerEntity => true;

    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
    {
        // Sanctum keepers are friendly at spawn and change mode on the same NPC.
        return lateInstantiation && (!entity.friendly || entity.ModNPC is SkyAiBoss) && !entity.CountsAsACritter;
    }

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        SilenceTimer = 0;
        _recordedDamage = 0;
        _pendingDevelopHits = 0;
        _developTick = 0;
        _developOwner = null;
        _awaitingPhysicsRestore = false;
        _hasSavedFlags = false;
        _origNoGravity = false;
        _origNoTileCollide = false;
    }

    public short SilenceTimer;

    private int _recordedDamage;
    private int _pendingDevelopHits;
    private int _developTick;
    private Player _developOwner;
    private bool _awaitingPhysicsRestore;
    private bool _hasSavedFlags;
    private bool _origNoGravity;
    private bool _origNoTileCollide;

    internal static void ApplyRealitySnapshot(NPC npc, Player owner, short duration, int developHits)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !LucidSnapshotPlayer.CanStrike(owner, npc))
        {
            return;
        }

        if (!npc.TryGetGlobalNPC(out LucidRealitySilenceGlobalNPC state))
        {
            return;
        }
        if (!state._hasSavedFlags && npc.realLife < 0 && npc.ModNPC is not SkyAiBoss)
        {
            state._origNoGravity = npc.noGravity;
            state._origNoTileCollide = npc.noTileCollide;
            state._hasSavedFlags = true;
        }

        if (duration > state.SilenceTimer)
        {
            state.SilenceTimer = duration;
        }

        if (developHits > state._pendingDevelopHits)
        {
            state._pendingDevelopHits = developHits;
        }

        state.ApplySnapshotPhysics(npc);
        state._developTick = Math.Max(1, duration - 45);
        state._developOwner = owner;
        npc.netUpdate = true;
    }

    private void ApplySnapshotPhysics(NPC npc)
    {
        if (!_hasSavedFlags || Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (npc.noGravity)
        {
            npc.noGravity = false;
            npc.netUpdate = true;
        }
        // Phasing targets must clear the last solid tile before enabling collision.
        if (npc.noTileCollide && !Collision.SolidCollision(npc.position, npc.width, npc.height))
        {
            npc.noTileCollide = false;
            npc.netUpdate = true;
        }
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        binaryWriter.Write(SilenceTimer);
        bitWriter.WriteBit(npc.noGravity);
        bitWriter.WriteBit(npc.noTileCollide);
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        short timer = binaryReader.ReadInt16();
        bool noGravity = bitReader.ReadBit();
        bool noTileCollide = bitReader.ReadBit();
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return;

        // A client can count down to zero before the authoritative restore arrives.
        // Do not override unrelated NPC physics outside this snapshot.
        SilenceTimer = timer;
        if (timer > 0 || _awaitingPhysicsRestore)
        {
            npc.noGravity = noGravity;
            npc.noTileCollide = noTileCollide;
        }
        _awaitingPhysicsRestore = timer > 0;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (InLucidTrueDamageStrike)
        {
            modifiers.DefenseEffectiveness *= 0f;
            modifiers.ArmorPenetration += 999999;
            if (npc.takenDamageMultiplier > 0f && npc.takenDamageMultiplier < 1f)
            {
                modifiers.TargetDamageMultiplier *= 1f / npc.takenDamageMultiplier;
            }
        }

        if (SilenceTimer > 0)
        {
            modifiers.FinalDamage *= 1.8f;
        }
    }

    public override void HitEffect(NPC npc, NPC.HitInfo hit)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && SilenceTimer > 0 && hit.Damage > 0)
            _recordedDamage = (int)Math.Min(12_000_000L, (long)_recordedDamage + hit.Damage);
    }

    public override bool PreAI(NPC npc)
    {
        if (SilenceTimer <= 0)
        {
            return true;
        }

        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (authority && (!LucidSnapshotPlayer.IsEquippedAuthoritative(_developOwner)
            || !LucidSnapshotPlayer.CanStrike(_developOwner, npc)))
        {
            EndSnapshot(npc);
            return true;
        }

        // Keep flying sanctum bosses in their arena. Other single-body targets fall.
        if (npc.ModNPC is SkyAiBoss)
            npc.velocity = Vector2.Zero;
        else
        {
            if (authority)
                ApplySnapshotPhysics(npc);

            npc.velocity.Y = MathF.Min(npc.velocity.Y + 0.45f, 12f);
            npc.velocity.X *= 0.86f;
            if (MathF.Abs(npc.velocity.X) < 0.04f)
                npc.velocity.X = 0f;
        }

        SilenceTimer--;
        if (!authority)
            return false;

        if (_pendingDevelopHits > 0 && --_developTick <= 0)
        {
            _developTick = 3;
            _pendingDevelopHits--;
            Player caster = _developOwner;
            int scaledBase = (int)MathF.Round(caster.GetTotalDamage(DamageClass.Generic).ApplyTo(120_000f));
            int hpBonus = (int)Math.Min((long)npc.life * 2 / 100, 250_000L);
            int totalBase = Math.Max(1, scaledBase + hpBonus);
            float critChance = caster.GetTotalCritChance(DamageClass.Generic) + 50f;
            LucidSnapshotPlayer.StrikeTrueDamage(npc, caster, totalBase, critChance, isReality: true);
        }

        if (SilenceTimer == 0 && LucidSnapshotPlayer.CanStrike(_developOwner, npc))
            LucidSnapshotPlayer.StrikeTrueDamage(npc, _developOwner, 1_920_000 + _recordedDamage * 2, 0f, isReality: true);

        if (SilenceTimer <= 0 || !LucidSnapshotPlayer.CanStrike(_developOwner, npc))
            EndSnapshot(npc);
        return false;
    }

    private void EndSnapshot(NPC npc)
    {
        SilenceTimer = 0;
        if (_hasSavedFlags)
        {
            npc.noGravity = _origNoGravity;
            npc.noTileCollide = _origNoTileCollide;
            _hasSavedFlags = false;
        }

        _recordedDamage = 0;
        _pendingDevelopHits = 0;
        _developOwner = null;
        npc.netUpdate = true;
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (SilenceTimer <= 0 || Main.netMode == NetmodeID.Server)
        {
            return;
        }

        drawColor = Color.Lerp(drawColor, new Color(188, 182, 174, drawColor.A), 0.45f);
        if (Main.rand.NextBool(7))
        {
            Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
            Dust dust = Dust.NewDustPerfect(pos, DustID.SilverCoin, new Vector2(0f, -0.55f), 110, new Color(210, 210, 215), 0.9f);
            dust.noGravity = true;
        }
    }
}
