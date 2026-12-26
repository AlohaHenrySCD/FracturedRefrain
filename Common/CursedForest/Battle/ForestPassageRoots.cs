using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestPassageRoots : ForestHazard
{
    internal const int Rush = 70, Arrive = 121, Recede = 162, Lifetime = 180;
    internal const float Run = 815;
    // A partner can be on the other side of the thicket when it grows.
    // Bound the thickness, and telegraph the *outer* route as well as the tunnel.
    private const int Step = 88, Count = 13, Thickness = 236, Close = 54;
    protected override int Finish => Lifetime;
    protected override bool Dangerous => Age is >= Close and < Recede;
    internal static float Distance(int age) => MathHelper.Lerp(-Run, Run, Ease((age - Rush) / (float)(Arrive - Rush)));
    internal static Vector2 Point(Vector2 center, float x) => center + new Vector2(x, 114 * MathF.Sin(x / 229));
    private static float Gap(float x) => 155 + 62 * Math.Abs(MathF.Sin(x / 229));
    private static float Edge(float x, int sign) => Point(Vector2.Zero, x).Y + sign * Gap(x);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        int index = (int)MathF.Round((targetHitbox.Center.X - Projectile.Center.X) / Step);
        for (int i = Math.Max(-Count, index - 1); i <= Math.Min(Count, index + 1); ++i)
        {
            int x = i * Step;
            float dx = Math.Abs(Projectile.Center.X + x - targetHitbox.Center.X) - targetHitbox.Width / 2f;
            if (dx > Step / 2)
                continue;
            float taper = Math.Max(0, dx * 1.4f);
            float high = targetHitbox.Top - Projectile.Center.Y, low = targetHitbox.Bottom - Projectile.Center.Y;
            float top = Edge(x, -1), bottom = Edge(x, 1);
            if (high < top - taper && low > top - Thickness || low > bottom + taper && high < bottom + Thickness)
                return true;
        }
        return false;
    }

    protected override void Effects()
    {
        if (Age == 2 || Age == Close)
            SoundEngine.PlaySound(SoundID.NPCDeath1 with { Pitch = -.7f }, Projectile.Center);
        if (Age == Rush)
            SoundEngine.PlaySound(SoundID.DD2_WyvernDiveDown, Projectile.Center);
        if (Age > Close || Age % 3 != 0)
            return;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float x = Main.rand.Next(-Count, Count + 1) * Step;
            Dust.NewDustPerfect(Projectile.Center + new Vector2(x, Edge(x, sign)), DustID.WoodFurniture,
                Vector2.UnitY * (-sign * 4));
        }
    }

    protected override void Draw(SpriteBatch batch, Texture2D texture, Vector2 center)
    {
        float progress = Ease(Age / (float)Close) * (1 - Ease((Age - Recede) / (float)(Lifetime - Recede)));
        for (int sign = -1; sign <= 1; sign += 2)
        {
            for (int i = -Count; i <= Count; i++)
            {
                float x = i * Step;
                float edge = Edge(x, sign);
                Vector2 root = center + new Vector2(x, edge + sign * Thickness);
                if (root.X < -Step || root.X > Main.screenWidth + Step)
                    continue;
                int offset = (i + Count) * 41 % texture.Width;
                Color tint = Color.Lerp(new Color(176, 157, 202), Color.White, offset / (float)texture.Width);
                if (Age < Close)
                    ForestInk.Bough(batch, texture, root, -Vector2.UnitY * sign, Thickness,
                        new Color(232, 152, 217) * .44f, offset);
                ForestInk.Bough(batch, texture, root, -Vector2.UnitY * sign, Thickness * progress,
                    tint * (Dangerous ? 1 : .63f), offset);
                ForestPuppet.Branch(batch, ForestPuppet.Sprite.Roots, root, sign < 0 ? 0 : MathHelper.Pi,
                    new Vector2(1.08f, 1f), tint * (Age < Close ? .8f : Math.Min(1, progress * 4)), i % 2 == 0 ? -1 : 1);
            }
            DrawVeins(batch, center, sign, progress);
        }
        if (Age > Arrive)
            return;
        float direction = Projectile.velocity.X;
        Vector2 last = Point(center, direction * Distance(Age));
        for (int i = 1; i <= 24; ++i)
        {
            float x = MathHelper.Lerp(Distance(Age), Run, i / 24f);
            Vector2 next = Point(center, direction * x);
            if (i % 3 == 0)
                ForestInk.Guide(batch, last, next, new Color(255, 223, 145), Ease(Age / (float)Rush));
            else
                ForestInk.Line(batch, last, next, 3, new Color(255, 168, 61));
            last = next;
        }
    }

    private void DrawVeins(SpriteBatch batch, Vector2 center, int sign, float progress)
    {
        // Thread a single strand of sap through the future tips, and keep the
        // dark connecting vine at the back so both routes remain readable.
        float warning = 1 - Ease((Age - Close + 6) / 10f);
        Vector2 back = Vector2.UnitY * (sign * Thickness);
        Vector2 previous = center + new Vector2(-Count * Step, Edge(-Count * Step, sign));
        for (int i = -Count + 1; i <= Count; ++i)
        {
            int x = i * Step;
            Vector2 tip = center + new Vector2(x, Edge(x, sign));
            if (tip.X >= -Step && previous.X <= Main.screenWidth + Step)
            {
                ForestPuppet.Cable(batch, previous + back, tip + back, .72f,
                    new Color(242, 181, 203) * (Age < Close ? .8f : progress));
                if (warning > 0)
                {
                    float pulse = .5f + .5f * MathF.Sin(.18f * Age - i * .65f);
                    Color sap = Color.Lerp(new Color(246, 76, 100), new Color(255, 190, 130), pulse) * warning;
                    ForestInk.Line(batch, previous, tip, 6, new Color(44, 16, 42) * warning);
                    ForestInk.Line(batch, previous, tip, 2.5f, sap);
                    ForestPuppet.Piece(batch, 12, tip, 0, new Vector2(.58f), new Color(255, 61, 53, 0) * (.49f * warning));
                    ForestPuppet.Piece(batch, 13, tip, 0, new Vector2(.22f + .11f * pulse), sap);
                }
            }
            previous = tip;
        }
    }
}
