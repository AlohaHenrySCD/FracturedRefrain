using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FracturedRefrain.Common.CursedForest;

public sealed class ForestPassageRoots : ForestHazard
{
    internal const int Rush = 62, Arrive = 112, Lifetime = 166;
    internal const float Run = 815;
    private const int Step = 88, Count = 13, Depth = 852, Close = 39, Recede = 148;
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
            if (high < Edge(x, -1) - taper && low > -Depth || low > Edge(x, 1) + taper && high < Depth)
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
                Vector2 root = center + new Vector2(x, sign * Depth);
                if (root.X < -Step || root.X > Main.screenWidth + Step)
                    continue;
                float edge = Edge(x, sign);
                if (Age < Close)
                {
                    Vector2 tip = center + new Vector2(x, edge);
                    ForestInk.Line(batch, tip - Vector2.UnitX * 42, tip + Vector2.UnitX * 42, 3,
                        new Color(255, 136, 105));
                }
                int offset = (i + Count) * 41 % texture.Width;
                Color tint = Color.Lerp(new Color(176, 157, 202), Color.White, offset / (float)texture.Width);
                ForestInk.Bough(batch, texture, root, -Vector2.UnitY * sign, (Depth - sign * edge) * progress,
                    tint * (Dangerous ? 1 : .63f), offset);
            }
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
}
