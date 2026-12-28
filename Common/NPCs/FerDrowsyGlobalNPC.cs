using System;
using System.IO;
using FracturedRefrain.Content.NPCs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.NPCs;

public sealed class FerDrowsyGlobalNPC : GlobalNPC
{
    private const float WakeBurstRadius = 115f;

    public override bool InstancePerEntity => true;

    public int DrowsyTimer;
    public int SourceFerWhoAmI = -1;

    internal bool BossChild { get; private set; }

    // SimpleStrikeNPC invokes HitEffect synchronously on *other* NPC instances.
    private static bool wakeBurstInProgress;

    public override bool AppliesToEntity(NPC entity, bool lateInstantiation)
    {
        // Only use type defaults here. Parent and realLife may differ at instantiation on peers.
        return lateInstantiation && !entity.friendly && !entity.townNPC && !entity.CountsAsACritter &&
            !entity.immortal && !FerKalton.HasBossTag(entity);
    }

    public override void OnSpawn(NPC npc, IEntitySource source)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && source is EntitySource_Parent { Entity: NPC parent } &&
            FerKalton.IsBossFamily(parent))
        {
            BossChild = true;
            npc.netUpdate = true;
        }
    }

    public override void SendExtraAI(NPC npc, BitWriter bitWriter, BinaryWriter binaryWriter)
    {
        bitWriter.WriteBit(BossChild);
        bitWriter.WriteBit(DrowsyTimer > 0);
        if (DrowsyTimer > 0)
            binaryWriter.Write((byte)Math.Min(byte.MaxValue, DrowsyTimer));
    }

    public override void ReceiveExtraAI(NPC npc, BitReader bitReader, BinaryReader binaryReader)
    {
        BossChild = bitReader.ReadBit();
        DrowsyTimer = bitReader.ReadBit() ? binaryReader.ReadByte() : 0;
    }

    public static void ApplyDrowsy(NPC npc, int duration, int sourceFerWhoAmI)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !FerKalton.IsValidNonBossTarget(npc))
        {
            return;
        }

        if (!npc.TryGetGlobalNPC(out FerDrowsyGlobalNPC globalNpc))
        {
            return;
        }

        int previous = globalNpc.DrowsyTimer;
        globalNpc.DrowsyTimer = Math.Max(globalNpc.DrowsyTimer, duration);
        globalNpc.SourceFerWhoAmI = sourceFerWhoAmI;
        if (previous != globalNpc.DrowsyTimer)
        {
            npc.netUpdate = true;
        }
    }

    public override bool PreAI(NPC npc)
    {
        if (DrowsyTimer <= 0)
        {
            return true;
        }

        if (!FerKalton.IsValidNonBossTarget(npc) ||
            Main.netMode != NetmodeID.MultiplayerClient && !SourceActive)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
                npc.netUpdate = true;
            DrowsyTimer = 0;
            SourceFerWhoAmI = -1;
            return true;
        }

        DrowsyTimer--;
        if (DrowsyTimer == 0)
        {
            SourceFerWhoAmI = -1;
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                npc.netUpdate = true;
            }
        }

        npc.velocity *= 0.80f;

        if (Main.netMode != NetmodeID.Server && (Main.GameUpdateCount + (uint)(npc.whoAmI * 5)) % 16u == 0u)
        {
            int dustType = Main.rand.NextBool() ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Vector2 pos = npc.Top + new Vector2(Main.rand.NextFloat(-npc.width * 0.42f, npc.width * 0.42f), -6f);
            Dust dust = Dust.NewDustPerfect(
                pos,
                dustType,
                new Vector2(Main.rand.NextFloat(-0.28f, 0.28f), -0.85f),
                95,
                default,
                Main.rand.NextFloat(0.8f, 1.08f));
            dust.noGravity = true;
        }

        return true;
    }

    private bool SourceActive => (uint)SourceFerWhoAmI < Main.maxNPCs &&
        Main.npc[SourceFerWhoAmI] is { active: true, IsShimmerVariant: false, ModNPC: Fer { Defending: true, IsRetreating: false } };

    public override void HitEffect(NPC npc, NPC.HitInfo hit)
    {
        if (DrowsyTimer <= 0)
        {
            return;
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            npc.netUpdate = true;

        if (wakeBurstInProgress || !FerKalton.IsNonBossHostileCategory(npc) ||
            Main.netMode != NetmodeID.MultiplayerClient && !SourceActive)
        {
            DrowsyTimer = 0;
            SourceFerWhoAmI = -1;
            return;
        }

        DrowsyTimer = 0;
        SourceFerWhoAmI = -1;

        if (Main.netMode != NetmodeID.Server)
        {
            SpawnWakeBurstVisuals(npc.Center);
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            wakeBurstInProgress = true;
            try
            {
                float radiusSq = WakeBurstRadius * WakeBurstRadius;
                foreach (NPC other in Main.ActiveNPCs)
                {
                    if (other.whoAmI == npc.whoAmI && npc.life <= 0)
                    {
                        continue;
                    }

                    if (!FerKalton.IsValidNonBossTarget(other))
                    {
                        continue;
                    }

                    if (Vector2.DistanceSquared(npc.Center, other.Center) > radiusSq)
                    {
                        continue;
                    }

                    int hitDir = other.Center.X >= npc.Center.X ? 1 : -1;
                    other.SimpleStrikeNPC(Fer.DefenseDamage(240), hitDir, crit: false, knockBack: 4.5f, noPlayerInteraction: true);
                }
            }
            finally
            {
                wakeBurstInProgress = false;
            }
        }
    }

    private static void SpawnWakeBurstVisuals(Vector2 center)
    {
        const int count = 14;
        for (int i = 0; i < count; i++)
        {
            float angle = MathHelper.TwoPi * i / count;
            Vector2 dir = angle.ToRotationVector2();
            int dustType = i % 2 == 0 ? DustID.DungeonSpirit : DustID.Enchanted_Gold;
            Dust dust = Dust.NewDustPerfect(
                center + dir * 10f,
                dustType,
                dir * Main.rand.NextFloat(2.8f, 4.6f),
                80,
                default,
                Main.rand.NextFloat(0.95f, 1.3f));
            dust.noGravity = true;
        }

        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.55f, Pitch = 0.35f }, center);
    }

    public override void OnKill(NPC npc)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        if (!FerKalton.IsNonBossHostileCategory(npc))
        {
            return;
        }

        int ferType = ModContent.NPCType<Fer>();
        foreach (NPC candidate in Main.ActiveNPCs)
        {
            if (candidate.type != ferType || candidate.ModNPC is not Fer fer)
            {
                continue;
            }

            if (!fer.Defending || fer.IsRetreating || candidate.IsShimmerVariant)
            {
                continue;
            }

            float radius = fer.CurrentDomainRadius;
            if (Vector2.DistanceSquared(npc.Center, candidate.Center) <= radius * radius)
            {
                fer.TrySpawnOrStackKaltonFromKill(npc.Center);
            }
        }
    }
}
