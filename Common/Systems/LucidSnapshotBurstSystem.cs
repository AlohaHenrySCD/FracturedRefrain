using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

/// <summary>
/// Authority-side scheduler for the 8-hit Starry Night true-damage release burst
/// triggered when releasing a dragged hostile target with Lucid Snapshot Case.
/// </summary>
public sealed class LucidSnapshotBurstSystem : ModSystem
{
    private const float BurstRadius = 340f;
    private const float BaseBurstDamage = 95_000f;

    private struct BurstEntry
    {
        public Vector2 Center;
        public Player Owner;
        public int RemainingHits;
        public int TickTimer;
    }

    private static readonly List<BurstEntry> ActiveBursts = new(16);
    private static readonly HashSet<int> HitRoots = new(32);

    public override void ClearWorld()
    {
        ActiveBursts.Clear();
    }

    public override void OnWorldUnload()
    {
        ActiveBursts.Clear();
    }

    internal static void EnqueueReleaseBurst(Vector2 center, Player owner)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            return;
        }

        if (ActiveBursts.Count >= 32)
        {
            ActiveBursts.RemoveAt(0);
        }

        ActiveBursts.Add(new BurstEntry
        {
            Center = LucidSnapshotPlayer.ClampToWorldSafe(center),
            Owner = owner,
            RemainingHits = 8,
            TickTimer = 0
        });
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || ActiveBursts.Count == 0)
        {
            return;
        }

        float radiusSq = BurstRadius * BurstRadius;

        for (int i = ActiveBursts.Count - 1; i >= 0; i--)
        {
            BurstEntry entry = ActiveBursts[i];
            if (entry.TickTimer > 0)
            {
                entry.TickTimer--;
                ActiveBursts[i] = entry;
                continue;
            }

            Player caster = entry.Owner;
            if (!LucidSnapshotPlayer.IsEquippedAuthoritative(caster) || entry.RemainingHits <= 0)
            {
                ActiveBursts.RemoveAt(i);
                continue;
            }

            int baseDmg = Math.Max(1, (int)MathF.Round(caster.GetTotalDamage(DamageClass.Generic).ApplyTo(BaseBurstDamage)));
            float critChance = caster.GetTotalCritChance(DamageClass.Generic) + 65f;

            HitRoots.Clear();
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (!LucidSnapshotPlayer.CanStrike(caster, npc) || Vector2.DistanceSquared(npc.Center, entry.Center) > radiusSq)
                    continue;

                NPC root = LucidSnapshotPlayer.DamageRoot(npc);
                if (LucidSnapshotPlayer.CanStrike(caster, root) && HitRoots.Add(root.whoAmI))
                    LucidSnapshotPlayer.StrikeTrueDamage(root, caster, baseDmg, critChance, isReality: false);
            }

            entry.RemainingHits--;
            entry.TickTimer = 1; // Skip one update between hits.
            if (entry.RemainingHits <= 0)
            {
                ActiveBursts.RemoveAt(i);
            }
            else
            {
                ActiveBursts[i] = entry;
            }
        }
    }
}
