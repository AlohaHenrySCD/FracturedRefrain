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
    private const int ServeTime = 120;
    private const int RelayTime = 54;
    private const int ReturnTime = 21;
    private const int Reach = 64;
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
            Vector2 point = Vector2.Lerp(Start, Landing - Vector2.UnitY * 56, t * (2 - t));
            point.Y -= (Phase == Flight.Serve ? 580 : 360) * t * (1 - t);
            point.Y += Math.Max(0, Age - Duration) * 4;
            return point;
        }

        public void Predict()
        {
            if (!Idle && Age < Duration + 12)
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
        }
    }

    private Vector2 Mark(Player target, bool soloSecond)
    {
        float edge = HalfWidth - Reach;
        float x = MathHelper.Clamp(target.Center.X - Court.X, -edge, edge);
        if (soloSecond)
        {
            float previous = first.Landing.X - Court.X;
            x = MathHelper.Clamp(x, previous - 128, previous + 128);
        }
        return Court + Vector2.UnitX * x;
    }

    private void Serve(ref Ball ball, Player target, bool soloSecond)
    {
        ball = new Ball
        {
            Phase = Flight.Serve,
            Start = NPC.Top,
            Landing = Mark(target, soloSecond),
            Receiver = byte.MaxValue
        };
        NPC.netUpdate = true;
    }

    private void Advance(ref Ball ball)
    {
        if (ball.Idle) return;
        ball.Predict();
        if (ball.Phase == Flight.Return)
        {
            if (ball.Age < ReturnTime) return;
            bool assisted = ball.Assisted;
            ball = default;
            NPC.netUpdate = true;
            int damage = (int)MathF.Round(NPC.lifeMax * .04f);
            var hit = new NPC.HitInfo { Damage = damage, SourceDamage = damage, DamageType = DamageClass.Default };
            NPC.StrikeNPC(hit, noPlayerInteraction: true);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendStrikeNPC(NPC, hit);
            if (Playing)
                Belly = Math.Max(Belly, assisted ? 180 : 120);
            return;
        }

        Vector2 point = ball.Position(NPC.Center);
        if (ball.Age >= ball.Duration - 24)
        {
            foreach (Player p in Main.ActivePlayers)
            {
                if (p.whoAmI == ball.Receiver || !OnCourt(p) || p.velocity.Y >= 0 ||
                    MathF.Abs(p.Center.X - point.X) > Reach || p.Top.Y - point.Y is < -12 or > Reach)
                    continue;

                NPC.PlayerInteraction(p.whoAmI);
                NPC.netUpdate = true;
                if (ball.Phase == Flight.Relay)
                {
                    ball.Assisted = true;
                    SendBack(ref ball, point);
                    return;
                }

                caught++;
                ball.Receiver = (byte)p.whoAmI;
                Player partner = NextPlayer(p.whoAmI, false);
                if (partner == null)
                    SendBack(ref ball, point);
                else
                {
                    ball.Start = point;
                    ball.Landing = Mark(partner, false);
                    ball.Phase = Flight.Relay;
                    ball.Age = 0;
                }
                return;
            }
        }

        if (ball.Age < ball.Duration + 12) return;
        if (ball.Phase == Flight.Relay)
        {
            SendBack(ref ball, point);
            return;
        }

        missed = true;
        Vector2 crest = ball.Landing - Vector2.UnitY * 14;
        ball = default;
        NPC.netUpdate = true;
        for (int side = -1; side <= 1; side += 2)
            Projectile.NewProjectile(NPC.GetSource_FromAI(), crest, Vector2.UnitX * (side * 7),
                ModContent.ProjectileType<Breaker>(), 24, 1, Main.myPlayer, NPC.whoAmI, Match);
    }

    private void SendBack(ref Ball ball, Vector2 point)
    {
        ball.Start = point;
        ball.Phase = Flight.Return;
        ball.Age = 0;
        NPC.netUpdate = true;
    }
}
