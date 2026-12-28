using System;
using System.IO;
using FracturedRefrain.Common.Projectiles;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.Hardmode.Puff;

internal enum Hazard { Blade, Jet, Wall, Needle }

public sealed partial class PuffCaptain
{
    private void Fire(Vector2 origin, Vector2 speed, Hazard kind, bool heavy)
    {
        if (!Authority) return;
        Projectile.NewProjectile(NPC.GetSource_FromAI(), origin, speed * BossPace.Speed, ModContent.ProjectileType<Breaker>(),
            heavy ? PuffRules.Heavy : PuffRules.Normal, 1, Main.myPlayer, NPC.whoAmI, Match, (int)kind);
    }

    private void Burst(Vector2 center, int count, bool penalty)
    {
        for (int i = 0; i < count; i++)
            Fire(center, (MathHelper.TwoPi * i / count).ToRotationVector2() * (penalty ? 11 : 8),
                penalty ? Hazard.Needle : Hazard.Blade, penalty || phase == 3);
    }

    private void Wall(int direction, bool heavy) =>
        Fire(Court + new Vector2(direction * (HalfWidth - 2), direction > 0 ? -144 : -218),
            new(-direction * (heavy ? 14 : 12), 0), Hazard.Wall, heavy);
}

public sealed class Breaker : ModProjectile
{
    public override string LocalizationCategory => "Puff.Projectiles";
    private Hazard Kind => (Hazard)(int)Projectile.ai[2];
    private int age;
    private int Delay => Kind switch { Hazard.Jet => 30, Hazard.Wall => 32, Hazard.Blade => 10, _ => 0 };
    private bool Live => age > Delay;

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.hostile = Projectile.ignoreWater = Projectile.netImportant = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 190;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SendExtraAI(BinaryWriter writer) => writer.Write((byte)age);
    public override void ReceiveExtraAI(BinaryReader reader) => age = reader.ReadByte();

    private PuffCaptain Captain
    {
        get
        {
            int index = (int)Projectile.ai[0];
            if ((uint)index >= Main.maxNPCs || !Main.npc[index].active ||
                Main.npc[index].ModNPC is not PuffCaptain captain ||
                !PuffRules.Bound(captain.Playing, index, captain.Match, Projectile.ai[0], Projectile.ai[1]))
                return null;
            return captain;
        }
    }

    private float JetTop => MathHelper.Lerp(0, -580, MathHelper.Clamp((age - Delay) / 6f, 0, 1));

    public override bool ShouldUpdatePosition() => Live;
    public override bool CanHitPlayer(Player target) => Live && Captain is { } c && c.OnCourt(target);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Kind is not (Hazard.Wall or Hazard.Jet)) return null;
        Vector2 p = Projectile.Center;
        float half = Kind == Hazard.Jet ? 32 : 40;
        if (targetHitbox.Right <= p.X - half || targetHitbox.Left >= p.X + half) return false;
        return Kind == Hazard.Jet ? targetHitbox.Bottom > p.Y + JetTop && targetHitbox.Top < p.Y + 580 :
            !PuffRules.InsideGap(targetHitbox.Top - p.Y, targetHitbox.Bottom - p.Y);
    }

    public override void AI()
    {
        age++;
        if (Captain is not { } c || MathF.Abs(Projectile.Center.X - c.Court.X) > PuffCaptain.HalfWidth ||
            Kind == Hazard.Jet && age > 56 || age >= 189)
        {
            if (Main.netMode != NetmodeID.MultiplayerClient) Projectile.Kill();
            return;
        }
        if (age == Delay && Main.netMode != NetmodeID.MultiplayerClient) Projectile.netUpdate = true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server || Captain is not { } c) return false;
        Vector2 p = Projectile.Center - Main.screenPosition;
        Color color = Live ? Color.Cyan : Color.Gold;
        if (Kind == Hazard.Wall)
        {
            Vector2 mid = new(p.X, c.Court.Y - Main.screenPosition.Y);
            Vector2 lip = Vector2.UnitY * PuffRules.Gap;
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 a = p + lip * i, b = mid + Vector2.UnitY * (580 * i);
                Water(a, b, 80, color);
                PuffCaptain.Stream(a - Vector2.UnitX * 40, a + Vector2.UnitX * 40, 6, Color.White);
            }
            PuffCaptain.Ring(p, PuffRules.Gap + 3, new Color(19, 45, 59));
            PuffCaptain.Ring(p, PuffRules.Gap, Color.LawnGreen);
            PuffCaptain.Stream(p, p + Projectile.velocity * 5, 3, color);
        }
        else if (Kind == Hazard.Jet)
        {
            Vector2 h = Vector2.UnitY * 580;
            Vector2 top = Live ? p + Vector2.UnitY * JetTop : p - h;
            Water(top, p + h, 64, color);
            PuffCaptain.Ring(p, Live ? 32 : 62 - age, color);
        }
        else
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Color tint = Kind == Hazard.Needle ? Color.OrangeRed : color;
            if (!Live)
            {
                // All six blades are stationary at the same point during
                // their ten-tick warning. Reveal each outbound bearing.
                Vector2 tip = p + dir * (24 + 2 * age);
                PuffCaptain.Stream(tip - dir * 16, tip, 5, tint);
            }
            else if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out var streak))
                Main.EntitySpriteDraw(streak, p, null, tint * .62f, dir.ToRotation(),
                    streak.Size() * new Vector2(.83f, .5f), new Vector2(.23f, .32f), SpriteEffects.None);
            PuffCaptain.Stream(p - dir * 10, p + dir * 10, 17, new Color(38, 26, 51), true);
            PuffCaptain.Stream(p - dir * 10, p + dir * 10, 12, tint, true);
            PuffCaptain.Stream(p - dir * 10, p + dir * 10, 4, Color.White);
        }
        return false;
    }

    private void Water(Vector2 top, Vector2 end, float width, Color color)
    {
        PuffCaptain.Stream(top, end, width, color * (Live ? .43f : .19f), true);
        PuffCaptain.Stream(top, end, Live ? 7 : 3, Live ? Color.White : Color.Gold);
        Vector2 edge = Vector2.UnitX * (width / 2 - 2);
        for (int side = -1; side <= 1; side += 2)
            PuffCaptain.Stream(top + edge * side, end + edge * side, 3, color * .92f);
        // Keep spray strictly between the two endpoints so a wave never
        // paints over the gap. Jets rise from the moving tip.
        int direction = Math.Sign(end.Y - top.Y);
        float length = Math.Abs(end.Y - top.Y);
        for (int n = 0; n * 96 < length; n++)
        {
            float distance = n * 96 + (age * (Live ? 9 : 4) + n * 41) % 96;
            if (distance >= length) continue;
            Vector2 foam = top + new Vector2(MathF.Sin(n * 7 + age * .13f) * width * .34f, direction * distance);
            PuffCaptain.Stream(foam, foam + Vector2.UnitY * (direction * Math.Min(29, length - distance)),
                5, Color.White * (Live ? .72f : .38f));
        }
    }
}
