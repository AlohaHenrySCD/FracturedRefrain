using System;
using System.Collections.Generic;
using FracturedRefrain.Common.Players;
using FracturedRefrain.Content.Items.Accessories;
using FracturedRefrain.Content.Items.Tools;
using FracturedRefrain.Content.NPCs;
using FracturedRefrain.Content.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Systems;

public sealed class RehearsalSystem : ModSystem
{
    private const int Radius = 32 * 16;
    private static Fer host;
    private static int elapsed, score;
    private static readonly Dictionary<long, RehearsalRewards> rewards = new();
    private static readonly RehearsalBall[] balls = new RehearsalBall[3];
    private static readonly Shot[] shots = new Shot[Main.maxProjectiles];

    private record struct Shot(int Owner, long Ticket, int Expires);

    // SetDefaults runs for both NewProjectile and the first SyncProjectile in a free slot.
    // The owner and damage are assigned afterwards. Sample them on the next player update.
    internal static void BeginShot(Projectile projectile)
    {
        int slot = projectile.whoAmI;
        if (host != null && (uint)slot < Main.maxProjectiles && Main.projectile[slot] == projectile)
            shots[slot] = new(-1, 0, elapsed + 60);
    }

    internal static bool Available(NPC npc) => ShatteredFirmamentSystem.InMainWorld && NPC.downedBoss1 &&
        !NPC.downedMoonlord && npc.active && !npc.IsShimmerVariant && npc.ModNPC is Fer { IsRetreating: false };

    internal static bool InRange(Player player) => host != null && player.active && !player.dead && !player.ghost &&
        player.WithinRange(host.NPC.Center, Radius) &&
        (Main.netMode != NetmodeID.Server || Netplay.Clients[player.whoAmI].State == 10);

    internal static void Join(Player player, NPC npc, long ticket)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !Available(npc) || !player.active || player.dead ||
            player.ghost || !player.WithinRange(npc.Center, 160f) || host != null && host != npc.ModNPC ||
            !player.GetModPlayer<RehearsalPlayer>().TryJoin(ticket))
            return;
        host = (Fer)npc.ModNPC;
        Tell(player, "Join", (RehearsalRules.Duration - elapsed + 59) / 60);
    }

    public override void ClearWorld() => Reset();

    private static void Reset()
    {
        host = null;
        elapsed = score = 0;
        rewards.Clear();
        Array.Clear(balls);
        Array.Clear(shots);
    }

    public override void PostUpdatePlayers()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || host == null)
            return;

        Player first = null;
        foreach (Player player in Main.ActivePlayers)
        {
            RehearsalPlayer member = player.GetModPlayer<RehearsalPlayer>();
            if (!InRange(player))
                member.Playing = false;
            if (member.Playing)
                first ??= player;
        }
        if (first == null || Main.npc[host.NPC.whoAmI].ModNPC != host || !Available(host.NPC))
        {
            Stop(false);
            return;
        }
        if (elapsed >= RehearsalRules.Duration)
        {
            Stop(true);
            return;
        }

        int count = RehearsalRules.Balls(elapsed);
        for (int i = 0; i < count; i++)
        {
            if (balls[i]?.Live == true)
                continue;
            int index = Projectile.NewProjectile(host.NPC.GetSource_FromAI(), host.NPC.Top, Vector2.Zero,
                ModContent.ProjectileType<RehearsalBall>(), 0, 0, Main.myPlayer);
            if (index >= Main.maxProjectiles || Main.projectile[index].ModProjectile is not RehearsalBall ball)
                continue;
            balls[i] = ball;
            Throw(ball, first, false, i % 2 == 0 ? 1 : -1);
        }

        for (int i = 0; i < count; i++)
        {
            RehearsalBall ball = balls[i];
            if (ball?.Live != true || ball.Locked)
                continue;

            foreach (Player player in Main.ActivePlayers)
            {
                if (!player.GetModPlayer<RehearsalPlayer>().Touches(ball.Projectile))
                    continue;
                Catch(player, ball);
                break;
            }
            if (ball.Overdue)
                Throw(ball, Nearest(ball.Projectile.Center, null) ?? first, false, 0);
        }
        CheckShots();
        elapsed++;
    }

    private static void Stop(bool finished)
    {
        foreach (Player player in Main.ActivePlayers)
        {
            RehearsalPlayer member = player.GetModPlayer<RehearsalPlayer>();
            if (member.Playing && finished)
                Tell(player, "Curtain", score);
            member.Playing = false;
        }
        foreach (RehearsalBall ball in balls)
            if (ball?.Live == true)
                ball.Projectile.Kill();
        Reset();
    }

    private static Player Nearest(Vector2 center, Player except)
    {
        Player target = null;
        float best = float.MaxValue;
        foreach (Player player in Main.ActivePlayers)
        {
            if (player == except || !player.GetModPlayer<RehearsalPlayer>().Playing)
                continue;
            float d = Vector2.DistanceSquared(player.Center, center);
            if (d < best)
            {
                best = d;
                target = player;
            }
        }
        return target;
    }

    private static void Throw(RehearsalBall ball, Player target, bool caught, int side)
    {
        Vector2 aim = target.Top;
        if (side != 0)
        {
            if (Math.Abs(aim.X + 56f * side - host.NPC.Center.X) > Radius - 32)
                side = -side;
            aim.X += 56f * side;
        }
        ball.Toss(aim, RehearsalRules.Duration - elapsed, caught);
    }

    // A slot and its network identity can both be reused. Only BeginShot opens a new window.
    private static void CheckShots()
    {
        foreach (Projectile shot in Main.ActiveProjectiles)
        {
            ref Shot seen = ref shots[shot.whoAmI];
            if (seen.Expires <= elapsed)
                continue;
            if ((uint)shot.owner >= Main.maxPlayers || !Main.player[shot.owner].active ||
                !shot.friendly || shot.hostile || shot.damage <= 0 ||
                shot.npcProj || shot.trap || shot.IsMinionOrSentryRelated || Main.projPet[shot.type])
            {
                seen = default;
                continue;
            }
            Player player = Main.player[shot.owner];
            RehearsalPlayer member = player.GetModPlayer<RehearsalPlayer>();
            if (seen.Owner == -1)
            {
                Item weapon = player.HeldItem;
                bool fired = member.ActiveShooter &&
                    (weapon.shoot == shot.type || weapon.useAmmo != 0 && shot.CountsAsClass(weapon.DamageType));
                seen = fired ? new(shot.owner, member.Ticket, seen.Expires) : default;
            }
            if (seen.Expires == 0 || seen.Owner != shot.owner || seen.Ticket != member.Ticket ||
                !member.Ready || ProjectileLoader.CanDamage(shot) == false)
                continue;
            foreach (RehearsalBall ball in balls)
            {
                if (ball?.Live != true || ball.Locked || !shot.Colliding(shot.Hitbox, ball.Projectile.Hitbox))
                    continue;
                seen = default;
                Catch(player, ball);
                break;
            }
        }
    }

    private static void Catch(Player player, RehearsalBall ball)
    {
        RehearsalPlayer member = player.GetModPlayer<RehearsalPlayer>();
        member.RecoveredBall();
        score++;
        Player peer = Nearest(ball.Projectile.Center, player);
        Throw(ball, peer ?? player, true, peer != null ? 0 : score % 2 == 0 ? 1 : -1);

        if (!rewards.TryGetValue(member.Ticket, out RehearsalRewards record))
        {
            if (rewards.Count >= Main.maxPlayers)
                return;
            rewards.Add(member.Ticket, record = new());
        }
        record.Catch(knot => knot
            ? GiveMissing(player, ModContent.ItemType<InertiaStarKnot>(), "KnotGift")
            : GiveMissing(player, ModContent.ItemType<BounceBell>(), "Gift"));
    }

    private static bool GiveMissing(Player player, int type, string message)
    {
        bool Equipped(Item[] slots) => Array.Exists(slots, item => item.type == type);
        if (player.HasItem(type) || Equipped(player.armor) ||
            Array.Exists(player.Loadouts, loadout => Equipped(loadout.Armor)))
            return true;

        // Match vanilla DropItemInstanced, targeting the catcher only, including when their bag is full.
        int slot = Item.NewItem(player.GetSource_Misc("FerRehearsal"), player.Hitbox, type, noBroadcast: true);
        if (slot >= Main.maxItems || !Main.item[slot].active || Main.item[slot].type != type)
            return false;
        if (Main.netMode == NetmodeID.Server)
        {
            Main.timeItemSlotCannotBeReusedFor[slot] = 54000;
            NetMessage.SendData(MessageID.InstancedItem, player.whoAmI, number: slot);
            Main.item[slot].active = false;
        }
        Tell(player, message, 0);
        return true;
    }

    private static void Tell(Player player, string line, int value)
    {
        string key = "Mods.FracturedRefrain.Rehearsal." + line;
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.SendChatMessageToClient(NetworkText.FromKey(key, value), Color.Wheat, player.whoAmI);
        else
            Main.NewText(Language.GetTextValue(key, value), Color.Wheat);
    }
}

// Stateless hook, no per-projectile allocation or AI outside a rehearsal.
public sealed class RehearsalShotTracker : GlobalProjectile
{
    public override void SetDefaults(Projectile entity) => RehearsalSystem.BeginShot(entity);
}
