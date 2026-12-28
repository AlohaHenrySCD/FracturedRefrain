using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FracturedRefrain.Common.Hardmode.Puff;

public sealed partial class PuffCaptain
{
    private ulong lastCatch = ulong.MaxValue;
    private const int ServeTime = 66;
    private const int RelayTime = 46;
    private const int ReturnTime = ServeTime / 3;
    private const int Reach = 48;
    private enum Flight : byte { Idle, Serve, Relay, Return }

    // Both balls live on the boss so the contact order and damage never depend
    // on projectile slots, ownership or client hit reports.
    private struct Ball
    {
        public Flight Phase;
        public int Age;
        public Vector2 Start, Landing;
        public byte Receiver;
        public bool Assisted;
        public int Pause;
        public readonly bool Idle => Phase == Flight.Idle;
        public readonly int Duration => Phase switch
        {
            Flight.Serve => ServeTime,
            Flight.Relay => RelayTime,
            _ => ReturnTime
        };

        public readonly Vector2 Position(Vector2 captain)
        {
            float t = Math.Min(1, (float)Age / Duration);
            if (Phase == Flight.Return)
                return Vector2.Lerp(Start, captain, t) - Vector2.UnitY * (240 * t * (1 - t));

            // Level out horizontally on approach. The last twelve frames
            // carry the ball from head height to the water.
            Vector2 point = Vector2.Lerp(Start, Landing, t * (2 - t));
            point.Y -= (Phase == Flight.Serve ? 580 : 360) * t * (1 - t);
            point.Y += Math.Max(0, Age - Duration) * 2;
            return point;
        }

        public void Predict()
        {
            if (Pause > 0) Pause--;
            else if (!Idle && Age < Duration + PuffRules.Grace)
                Age++;
        }

        public readonly void Write(BinaryWriter writer)
        {
            writer.Write((byte)Phase);
            if (Idle) return;
            writer.Write((byte)Age);
            writer.WriteVector2(Start);
            writer.WriteVector2(Landing);
            writer.Write(Receiver);
            writer.Write(Assisted);
            writer.Write((byte)Pause);
        }

        public void Read(BinaryReader reader)
        {
            this = default;
            Phase = (Flight)reader.ReadByte();
            if (Idle) return;
            Age = reader.ReadByte();
            Start = reader.ReadVector2();
            Landing = reader.ReadVector2();
            Receiver = reader.ReadByte();
            Assisted = reader.ReadBoolean();
            Pause = reader.ReadByte();
        }
    }

    private void Serve(ref Ball ball, Player target, bool fake)
    {
        Vector2 mark = ClampAim(target.Center + target.velocity * 12);
        // Keep the live mark off the stationary target so a catch takes deliberate movement.
        mark.X += mark.X > Court.X ? -110 : 110;
        if (fake)
        {
            mark.X += mark.X > Court.X ? -224 : 224;
            mark.Y += mark.Y > Court.Y - 170 ? -138 : 138;
            mark.Y = MathHelper.Clamp(mark.Y, Court.Y - 320, Court.Y - 80);
        }
        ball = new Ball { Phase = Flight.Serve, Start = NPC.Top, Landing = mark, Receiver = byte.MaxValue };
    }

    private bool Intercepts(Player p, Vector2 point, bool fake = false)
    {
        Rectangle box = Utils.CenteredRectangle(point, new Vector2(Reach * 2));
        if (p.Hitbox.Intersects(box)) return true;
        Item item = p.HeldItem;
        if (p.itemAnimation > 0 && item.damage > 0 && !item.noMelee)
        {
            float reach = Math.Max(item.width, item.height) * p.GetAdjustedItemScale(item);
            if ((point.X - p.Center.X) * p.direction >= 0 && Vector2.Distance(p.Center, point) <= reach + Reach)
                return true;
        }
        foreach (Projectile shot in Main.ActiveProjectiles)
            if (shot.owner == p.whoAmI && shot.friendly && !shot.hostile && shot.damage > 0 &&
                PuffRules.AcceptShot(fake, shot.minion, shot.sentry, ProjectileID.Sets.MinionShot[shot.type],
                    ProjectileID.Sets.SentryShot[shot.type]) &&
                ProjectileLoader.CanDamage(shot) != false && shot.Colliding(shot.Hitbox, box))
                return true;
        return false;
    }

    private Vector2 FinaleRay(int index)
    {
        float angle = (first.Landing - NPC.Center).ToRotation() + index * .16f;
        return angle.ToRotationVector2();
    }

    private void Rally()
    {
        first.Predict();
        second.Predict();
        if (first.Phase == Flight.Return)
        {
            if (first.Age < ReturnTime) return;
            int factor = PuffRules.Multiplier(first.Assisted);
            int damage = (int)MathF.Round(NPC.lifeMax * .04f) * factor;
            ClearCourt();
            stunTime = PuffRules.Stun * factor;
            Begin(Act.Stunned, Main.player[NPC.target]);
            var hit = new NPC.HitInfo { Damage = damage, SourceDamage = damage, DamageType = DamageClass.Default };
            NPC.StrikeNPC(hit, noPlayerInteraction: true);
            if (Main.netMode == NetmodeID.Server) NetMessage.SendStrikeNPC(NPC, hit);
            return;
        }
        if (first.Pause > 0) return;
        bool relay = first.Phase == Flight.Relay;
        Vector2 point = first.Position(NPC.Center);
        if (PuffRules.Window(first.Age, first.Duration))
        {
            // Evaluate the decoy first, at most once per serve, even for piercing shots.
            if (!second.Idle)
            {
                Vector2 decoy = second.Position(NPC.Center);
                foreach (Player p in Main.ActivePlayers)
                    if (OnCourt(p) && Intercepts(p, decoy, fake: true))
                    {
                        Burst(decoy, 14, true);
                        second = default;
                        NPC.netUpdate = true;
                        break;
                    }
            }
            foreach (Player p in Main.ActivePlayers)
            {
                if (!OnCourt(p) || !Intercepts(p, point) ||
                    !PuffRules.Claim(p.whoAmI, first.Receiver, Main.GameUpdateCount, ref lastCatch)) continue;
                NPC.PlayerInteraction(p.whoAmI);
                Player partner = relay ? null : NextPlayer(p.whoAmI, false);
                Vector2 landing = NPC.Center;
                if (partner != null)
                {
                    landing = ClampAim(partner.Center);
                    landing.X += landing.X > Court.X ? -96 : 96;
                }
                first = new Ball
                {
                    Phase = partner == null ? Flight.Return : Flight.Relay,
                    Start = point, Landing = landing,
                    Receiver = (byte)p.whoAmI, Assisted = relay, Pause = 5
                };
                second = default;
                NPC.netUpdate = true;
                return;
            }
        }
        if (first.Age < first.Duration + PuffRules.Grace) return;
        if (relay)
        {
            first.Phase = Flight.Return;
            first.Start = point;
            first.Age = 0;
            NPC.netUpdate = true;
            return;
        }
        if (phase == 3)
            for (int i = -4; i <= 4; i++)
                Fire(NPC.Center, FinaleRay(i) * 13, Hazard.Needle, true);
        Burst(new(point.X, Court.Y), 18, true);
        Wall(point.X < Court.X ? -1 : 1, true);
        first = second = default;
        Resume();
    }
}
