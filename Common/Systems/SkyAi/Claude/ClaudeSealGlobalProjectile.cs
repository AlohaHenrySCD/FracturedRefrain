using System.IO;
using FracturedRefrain.Common.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Systems.SkyAi.Claude;

public sealed class ClaudeSealGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => lateInstantiation &&
        (entity.friendly || entity.CountsAsClass(DamageClass.Magic) || entity.CountsAsClass(DamageClass.Ranged) ||
         ClaudeArsenal.IsSummon(entity));

    private Vector2 initialDir;
    private bool discard, straight, watchTurn, channelExempt, meleeSource;

    internal static bool AllowsHit(Projectile p)
    {
        if (ProjectileID.Sets.IsAWhip[p.type] || p.CountsAsClass(DamageClass.SummonMeleeSpeed))
            return true;
        if (ClaudeArsenal.IsSummon(p))
            return false;
        // Check at hit time too. Vanilla sets the Bee Keeper bees' damage class AFTER OnSpawn.
        if (!p.CountsAsClass(DamageClass.Melee) &&
            !(p.TryGetGlobalProjectile(out ClaudeSealGlobalProjectile seal) && seal.meleeSource))
            return true;
        return p.type is ProjectileID.TerraBlade2 or ProjectileID.Excalibur or ProjectileID.TrueExcalibur or
            ProjectileID.TheHorsemansBlade || p.type == ProjectileID.NightsEdge && System.Math.Abs(p.ai[0]) >= .2f;
    }

    internal static bool Guided(int type) => type is ProjectileID.Typhoon or ProjectileID.NebulaArcanum or
        ProjectileID.NebulaArcanumSubshot or ProjectileID.NebulaBlaze1 or ProjectileID.NebulaBlaze2 or
        ProjectileID.LostSoulFriendly or ProjectileID.Bat or ProjectileID.SpiritFlame or
        ProjectileID.RainbowRodBullet or ProjectileID.MagicMissile or ProjectileID.Flamelash or ProjectileID.SpectreWrath;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        if (Main.netMode == NetmodeID.Server || projectile.owner != Main.myPlayer || !SkyAiWorldSystem.InSky)
            return;

        Player player = Main.player[projectile.owner];
        Item item = source is IEntitySource_WithStatsFromItem use && use.Player == player ? use.Item : null;
        if (source is EntitySource_Parent { Entity: Projectile parent } && parent.owner == projectile.owner &&
            parent.TryGetGlobalProjectile(out ClaudeSealGlobalProjectile origin))
        {
            channelExempt = origin.channelExempt;
            meleeSource = origin.meleeSource || parent.CountsAsClass(DamageClass.Melee);
        }
        meleeSource |= item != null && !ClaudeArsenal.Whip(item) && item.CountsAsClass(DamageClass.Melee);
        channelExempt |= projectile.type is ProjectileID.LastPrism or ProjectileID.LastPrismLaser ||
            item is { channel: true } && item.CountsAsClass(DamageClass.Magic) && !Guided(projectile.type);
        if (channelExempt || !projectile.friendly || SkyAiClaudePlayer.ActiveBoss(projectile.owner) == null ||
            item != null && ClaudeArsenal.Whip(item))
            return;
        bool ammo = item != null && item.CountsAsClass(DamageClass.Ranged);
        if (!ammo && !Guided(projectile.type) && !projectile.CountsAsClass(DamageClass.Magic) &&
            (item == null || !item.CountsAsClass(DamageClass.Magic)))
            return;

        // Spirit Flame, among others, starts stationary and acquires its own direction later.
        initialDir = projectile.velocity.SafeNormalize((Main.MouseWorld - player.MountedCenter)
            .SafeNormalize(Vector2.UnitX * player.direction));
        straight = ammo || Guided(projectile.type);
        if (straight || item != null && SkyAiClaudePlayer.TripleMana(item))
            return;

        watchTurn = projectile.velocity != Vector2.Zero && !projectile.minion && !projectile.sentry;
        if (item != null && item.CountsAsClass(DamageClass.Magic) &&
            player.GetModPlayer<SkyAiClaudePlayer>().DiscardFromVolley(item))
        {
            discard = true;
            projectile.Kill();
        }
    }

    // A discarded Lunar Flare must not explode at the muzzle or spawn children.
    public override bool PreKill(Projectile projectile, int timeLeft) => !discard;

    public override bool PreAI(Projectile projectile)
    {
        if (SkyAiEncounterSystem.LocalSession is not { Kind: SkyAiKind.Claude, Fighting: true } ||
            !ClaudeArsenal.IsSummon(projectile) || SkyAiClaudePlayer.ActiveBoss(projectile.owner) == null)
            return true;
        // Let the owner replicate despawn normally. Never strip buffs or touch another player's slots.
        projectile.Kill();
        return false;
    }

    public override void PostAI(Projectile projectile)
    {
        if (!projectile.active || !straight && !watchTurn)
            return;

        if (SkyAiEncounterSystem.Get(SkyAiKind.Claude) is not { Fighting: true } session ||
            !SkyAiEncounterSystem.IsMember(projectile.owner, session.Kind, session.Id) ||
            !session.Inside(Main.player[projectile.owner].Center))
        {
            straight = watchTurn = false;
            return;
        }

        float speed = projectile.velocity.Length();
        if (speed <= 0f || !float.IsFinite(speed))
            return;
        if (!straight)
        {
            Vector2 toward = (session.Boss.NPC.Center - projectile.Center).SafeNormalize(Vector2.Zero);
            Vector2 current = projectile.velocity / speed;
            if (Vector2.Dot(current, toward) <= Vector2.Dot(initialDir, toward) + 0.00001f)
                return;
            straight = true;
            projectile.netUpdate = true;
        }
        projectile.velocity = initialDir * speed;
    }

    // NewProjectile still emits SyncProjectile after an OnSpawn kill. Carry the discard through
    // the server relay, and synchronize locked directions even for initially stationary shots.
    public override void SendExtraAI(Projectile projectile, BitWriter bits, BinaryWriter writer)
    {
        bits.WriteBit(discard);
        bits.WriteBit(straight);
        if (straight)
            writer.WriteVector2(initialDir);
    }

    public override void ReceiveExtraAI(Projectile projectile, BitReader bits, BinaryReader reader)
    {
        discard = bits.ReadBit();
        straight = bits.ReadBit();
        if (straight)
        {
            Vector2 direction = reader.ReadVector2();
            if (direction.LengthSquared() is >= .99f and <= 1.01f)
                initialDir = direction;
            else
                straight = false;
        }
        if (discard)
            projectile.active = false;
    }
}
