using System;
using System.IO;
using FracturedRefrain.Common.Harbor;
using FracturedRefrain.Common.Net;
using FracturedRefrain.Content.Projectiles.SteelShudder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.SteelShudder;

// Bind intent to the resident under the cursor. A passer-by crossing the shot is never a target.
internal readonly record struct SteelAttack(byte Slot, byte Room, byte Hand, int Serial, int Identity, Vector2 Aim)
{
    internal void Write(BinaryWriter w)
    {
        w.Write((byte)PacketType.SteelAttack);
        w.Write(Slot);
        w.Write(Room);
        w.Write(Hand);
        w.Write(Serial);
        w.Write(Identity);
        w.Write(Aim.X);
        w.Write(Aim.Y);
    }

    internal static SteelAttack Read(BinaryReader r) => new(r.ReadByte(), r.ReadByte(), r.ReadByte(),
        r.ReadInt32(), r.ReadInt32(), new(r.ReadSingle(), r.ReadSingle()));

    internal static bool Weapon(Item item) => item.damage > 0 && item.pick <= 0 && item.axe <= 0 &&
        item.hammer <= 0 && !item.CountsAsClass(DamageClass.Summon);

    internal static bool Using(Player p) => p.active && !p.dead && !p.ghost && !p.noItems && !p.CCed &&
        p.selectedItem is >= 0 and < 50 && (p.itemAnimation > 0 || p.controlUseItem) &&
        Weapon(p.HeldItem);

    internal static SteelAttack? Aimed(Player player, int identity)
    {
        if (!SteelLawSystem.Active || player.whoAmI != Main.myPlayer || Main.netMode == NetmodeID.Server ||
            player.mouseInterface || !Using(player) || player.GetModPlayer<HarborPlayer>().Region != SteelMap.Region)
            return null;
        Vector2 aim = Main.MouseWorld;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is SteelResident r && npc.Hitbox.Contains(aim.ToPoint()) && r.SameSpace(player))
                return new((byte)npc.whoAmI, (byte)(r.Room + 1), (byte)player.selectedItem, r.Serial, identity, aim);
        return null;
    }

    internal bool TryStrike(Player p)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !SteelLawSystem.Active || Slot >= Main.maxNPCs ||
            Serial <= 0 || Identity < -1 || Identity >= Main.maxProjectiles || !float.IsFinite(Aim.X) || !float.IsFinite(Aim.Y) ||
            Main.npc[Slot].ModNPC is not SteelResident r || r.Serial != Serial || Room != r.Room + 1 ||
            !r.NPC.active || r.NPC.life <= 0 || !r.SameSpace(p) || !p.active || p.dead || p.ghost || p.CCed ||
            p.noItems || Hand >= 50 || p.selectedItem != Hand || !Weapon(p.HeldItem))
            return false;
        NPC npc = r.NPC;
        Item item = p.HeldItem;
        int damage = p.GetWeaponDamage(item);
        if (Identity == -1)
        {
            float reach = Math.Clamp(item.Size.Length() * p.GetAdjustedItemScale(item) + 36, 48, 180);
            Point cursor = Aim.ToPoint();
            if (!Using(p) || item.noMelee || item.useStyle != ItemUseStyleID.Swing ||
                !item.CountsAsClass(DamageClass.Melee) || (Aim.X - p.Center.X) * p.direction < -4 ||
                !r.Matches(box => box.Contains(cursor) && r.Visible(p, box)) ||
                !p.WithinRange(Aim, reach) || npc.immune[p.whoAmI] > 0)
                return false;
            npc.immune[p.whoAmI] = Math.Max(1, p.itemAnimation);
        }
        else
        {
            var contacts = p.GetModPlayer<SteelPlayer>().Contacts;
            if (contacts.TryGetValue(Identity, out var flight))
            {
                if (!flight.Consume(p, r, this)) return false;
            }
            else
            {
                Projectile shot = null;
                foreach (Projectile q in Main.ActiveProjectiles)
                    if (q.owner == p.whoAmI && q.identity == Identity)
                    {
                        shot = q;
                        break;
                    }
                if (shot == null || !shot.TryGetGlobalProjectile(out flight) ||
                    !flight.Confirm(shot, p, npc, this)) return false;
            }
            damage = Math.Min(flight.ContactDamage, damage + 100);
        }

        // StrikeNPC accepts an explicit HitInfo even with dontTakeDamage set. Never expose a vulnerable frame.
        NPC.HitInfo hit = new() { Damage = Math.Max(1, damage - npc.defense / 2),
            HitDirection = npc.Center.X < p.Center.X ? -1 : 1, DamageType = item.DamageType };
        int life = npc.life;
        npc.StrikeNPC(hit, noPlayerInteraction: true);
        if (npc.life >= life) return false;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendStrikeNPC(npc, hit);
        npc.netUpdate = true;
        p.GetModPlayer<SteelPlayer>().OpenCase();
        return true;
    }
}

internal sealed class SteelSwing : GlobalItem
{
    public override bool Shoot(Item item, Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (SteelAttack.Aimed(player, -1) is SteelAttack hit)
            player.GetModPlayer<SteelPlayer>().Shot = (source, type, hit, Main.GameUpdateCount);
        return true;
    }

    public override void UseAnimation(Item item, Player player)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer) return;
        var state = player.GetModPlayer<SteelPlayer>();
        state.Swing = !item.noMelee && item.useStyle == ItemUseStyleID.Swing && item == player.HeldItem &&
            item.CountsAsClass(DamageClass.Melee) && SteelAttack.Aimed(player, -1) is SteelAttack hit
            ? (item, hit) : null;
    }

    public override void UseItemHitbox(Item item, Player player, ref Rectangle hitbox, ref bool noHitbox)
    {
        if (Main.netMode == NetmodeID.Server || player.whoAmI != Main.myPlayer || noHitbox ||
            player.itemAnimation <= 0 || !SteelAttack.Weapon(item)) return;
        var state = player.GetModPlayer<SteelPlayer>();
        if (state.Swing is not { } swing || swing.Weapon != item || item != player.HeldItem) return;
        SteelAttack hit = swing.Hit;
        NPC npc = Main.npc[hit.Slot];
        if (player.selectedItem != hit.Hand || !npc.active || npc.ModNPC is not SteelResident r ||
            r.Serial != hit.Serial || !r.SameSpace(player) || !hitbox.Intersects(npc.Hitbox) ||
            npc.immune[player.whoAmI] != 0) return;
        state.Swing = null;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: player.whoAmI);
        SteelNetwork.Attack(hit);
    }
}

internal sealed class SteelFlight : GlobalProjectile
{
    public override bool InstancePerEntity => true;
    private SteelAttack? aimed;
    private Vector2 start, direction, previous;
    private int weapon, owner;
    private bool sent, spent;

    // No general "homing" flag exists. Admit ordinary vanilla shafts/rounds/bolts and
    // unmodified mod bullet AI only. Custom guidance, explosives and secondary AI fail closed.
    private static bool Direct(Projectile q) => q.friendly && !q.hostile && q.damage > 0 &&
        !q.minion && !q.sentry && !q.IsMinionOrSentryRelated && !q.CountsAsClass(DamageClass.Summon) &&
        !Main.projPet[q.type];

    internal static bool Straight(Projectile q)
    {
        if (!Direct(q) || q.velocity.LengthSquared() < 1) return false;
        if (q.ModProjectile is SteelRound) return true;
        int type = q.ModProjectile?.AIType ?? q.type;
        if (q.ModProjectile is ModProjectile mod)
        {
            Type implementation = mod.GetType();
            bool Vanilla(string method) => implementation.GetMethod(method, Type.EmptyTypes)?.DeclaringType == typeof(ModProjectile);
            if (q.aiStyle != ProjAIStyleID.Arrow || !Vanilla(nameof(ModProjectile.AI)) ||
                !Vanilla(nameof(ModProjectile.PreAI)) || !Vanilla(nameof(ModProjectile.PostAI))) return false;
            if (type <= 0) return true;
        }
        return type is ProjectileID.Bullet or ProjectileID.BulletHighVelocity or ProjectileID.SilverBullet or
            ProjectileID.CrystalBullet or ProjectileID.CursedBullet or ProjectileID.IchorBullet or ProjectileID.VenomBullet or
            ProjectileID.WoodenArrowFriendly or ProjectileID.FireArrow or ProjectileID.FrostburnArrow or
            ProjectileID.UnholyArrow or ProjectileID.HellfireArrow or ProjectileID.HolyArrow or ProjectileID.JestersArrow or
            ProjectileID.CursedArrow or ProjectileID.IchorArrow or ProjectileID.VenomArrow or
            ProjectileID.AmethystBolt or ProjectileID.TopazBolt or ProjectileID.SapphireBolt or ProjectileID.EmeraldBolt or
            ProjectileID.RubyBolt or ProjectileID.DiamondBolt or ProjectileID.AmberBolt or ProjectileID.WandOfSparkingSpark;
    }

    public override void OnSpawn(Projectile q, IEntitySource source)
    {
        if (!SteelLawSystem.Active || source is not EntitySource_ItemUse_WithAmmo use ||
            use.Player.whoAmI != q.owner || use.Item != use.Player.HeldItem ||
            use.Player.GetModPlayer<SteelPlayer>().Shot is not { } shot || shot.Source != use ||
            shot.Type != q.type || shot.Tick != Main.GameUpdateCount || !Straight(q))
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            NetMessage.SendData(MessageID.PlayerControls, number: q.owner);
        Arm(q, use.Player, shot.Hit with { Identity = q.identity });
    }

    private void Arm(Projectile q, Player player, SteelAttack hit)
    {
        if (spent || aimed != null || !SteelAttack.Using(player) || player.selectedItem != hit.Hand ||
            hit.Slot >= Main.maxNPCs || Main.npc[hit.Slot].ModNPC is not SteelResident r ||
            !r.NPC.active || !r.SameSpace(player) || r.Serial != hit.Serial || hit.Identity != q.identity ||
            !float.IsFinite(hit.Aim.X) || !float.IsFinite(hit.Aim.Y) || !player.WithinRange(q.Center, 180) ||
            !player.WithinRange(hit.Aim, 1600) || !Straight(q))
            return;
        Item item = player.HeldItem;
        if (item.shoot <= ProjectileID.None || item.shoot != q.type && item.useAmmo != AmmoID.Bullet && item.useAmmo != AmmoID.Arrow)
            return;
        if (hit.Room != r.Room + 1 || !r.Matches(box => box.Contains(hit.Aim.ToPoint()))) return;
        direction = Vector2.Normalize(q.velocity);
        if (Vector2.Dot(direction, (hit.Aim - q.Center).SafeNormalize(direction)) < .95f)
            return;
        start = previous = q.Center;
        aimed = hit;
        weapon = item.type;
        owner = player.whoAmI;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            player.GetModPlayer<SteelPlayer>().Contacts.Remove(q.identity);
    }

    public override void SendExtraAI(Projectile q, BitWriter bits, BinaryWriter w)
    {
        bits.WriteBit(aimed.HasValue);
        aimed?.Write(w);
    }

    public override void ReceiveExtraAI(Projectile q, BitReader bits, BinaryReader r)
    {
        if (!bits.ReadBit()) return;
        byte kind = r.ReadByte();
        var hit = SteelAttack.Read(r);
        if (kind == (byte)PacketType.SteelAttack && Main.netMode == NetmodeID.Server &&
            SteelLawSystem.Active && (uint)q.owner < Main.maxPlayers)
            Arm(q, Main.player[q.owner], hit);
    }

    private bool Linear(Vector2 center, Vector2 velocity) => velocity.LengthSquared() >= 1 &&
        Vector2.Dot(direction, Vector2.Normalize(velocity)) > .995f &&
        Math.Abs(Vector2.Dot(center - start, new Vector2(-direction.Y, direction.X))) < 12 &&
        Vector2.DistanceSquared(start, center) <= 1700 * 1700;

    private static bool Crosses(Rectangle box, Vector2 a, Vector2 b)
    {
        float point = 0;
        return a != b && Collision.CheckAABBvLineCollision(box.Location.ToVector2(), box.Size(),
            a, b, 4, ref point);
    }

    // Keep only the observed segment that crossed the locked target, independent
    // of the lifetime of the projectile slot. A kill can precede packet 150.
    private (Vector2 From, Vector2 To, Rectangle Box, uint Tick) contact;
    internal int ContactDamage { get; private set; }
    internal bool Recent => !spent && ContactDamage > 0 && Main.GameUpdateCount - contact.Tick < SteelResident.Window;

    private void Trace(Projectile q, Vector2 end, Vector2 velocity)
    {
        if (aimed is not SteelAttack hit || spent || sent) return;
        NPC npc = Main.npc[hit.Slot];
        if (!npc.active || npc.ModNPC is not SteelResident r || r.Serial != hit.Serial ||
            q.identity != hit.Identity || q.owner != owner || !Linear(end, velocity) || !Direct(q))
        {
            spent = true;
            return;
        }
        Vector2 from = previous;
        previous = end;
        if (from == end) return;
        if (Main.netMode != NetmodeID.MultiplayerClient)
            Record(q, r, from, end);
        if (Main.netMode != NetmodeID.Server && q.owner == Main.myPlayer && Crosses(npc.Hitbox, from, end))
        {
            sent = true;
            SteelNetwork.Attack(hit);
        }
    }

    private void Record(Projectile q, SteelResident resident, Vector2 from, Vector2 end)
    {
        if (!resident.Matches(box =>
        {
            if (!Crosses(box, from, end)) return false;
            contact = (from, end, box, Main.GameUpdateCount);
            return true;
        })) return;
        ContactDamage = q.damage;
        Main.player[owner].GetModPlayer<SteelPlayer>().Contacts[q.identity] = this;
    }

    public override void PostAI(Projectile q) => Trace(q, q.Center, q.velocity);

    public override bool OnTileCollide(Projectile q, Vector2 oldVelocity)
    {
        // HandleMovement has clipped velocity to the wall but hasn't moved the projectile yet.
        Trace(q, q.Center + q.velocity, oldVelocity);
        return true;
    }

    public override bool PreKill(Projectile q, int timeLeft)
    {
        if (!Recent) Trace(q, q.Center, q.velocity);
        return true;
    }

    internal bool Consume(Player p, SteelResident r, SteelAttack hit)
    {
        if (!Recent || aimed != hit || p.whoAmI != owner || p.HeldItem.type != weapon || !SteelAttack.Weapon(p.HeldItem) ||
            r.Serial != hit.Serial || !r.Visible(p, contact.Box) ||
            !Crosses(contact.Box, contact.From, contact.To)) return false;
        spent = true;
        p.GetModPlayer<SteelPlayer>().Contacts.Remove(hit.Identity);
        return true;
    }

    internal bool Confirm(Projectile q, Player p, NPC npc, SteelAttack hit)
    {
        if (spent || aimed != hit || q.owner != p.whoAmI || q.identity != hit.Identity ||
            p.HeldItem.type != weapon || !Straight(q) || !Linear(q.Center, q.velocity) ||
            npc.ModNPC is not SteelResident r) return false;
        Trace(q, q.Center, q.velocity);
        // 27 (spawn), 150 and 29 (kill) may arrive in one network pump, before
        // the server has simulated movement. Keep the original one-tick allowance,
        // stopping at the first solid tile even on a high-velocity shot.
        if (!Recent && !spent && q.active && Main.netMode == NetmodeID.Server)
        {
            Vector2 step = q.velocity * (q.extraUpdates + 1);
            Vector2 end = q.Center + step;
            if (Linear(end, q.velocity))
            {
                int parts = Math.Max(1, (int)Math.Ceiling(step.Length() / 8));
                Vector2 delta = step / parts;
                Vector2 position = q.position;
                for (int i = 0; i < parts; i++)
                {
                    Vector2 move = Collision.TileCollision(position, delta, q.width, q.height, true, true);
                    position += move;
                    if (move != delta) break;
                }
                Record(q, r, q.Center, position + q.Size * .5f);
            }
        }
        return Consume(p, r, hit);
    }
}
