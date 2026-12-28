using System;
using FracturedRefrain.Common.Visuals;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;

namespace FracturedRefrain.Common.Hardmode.CrimsonTailor;

public sealed partial class TailorView
{
    private static Texture2D costume;
    private static Asset<Texture2D> upperBlade, lowerBlade, legs;
    private const int Width = 240, Height = 256;
    private static readonly Vector2 Waist = new(120, 128);
    private static readonly Vector2 Collar = new(120, 86);
    private static readonly Vector2 Shoulder = new(95, 86);
    private static readonly Vector2 Elbow = new(81, 108);
    private static readonly Vector2 Grip = new(55, 139);
    private static readonly Color FarTint = new(206, 199, 235);

    // One readback on the render thread. The left panel keeps the coat, the right panel
    // contains the original sleeves. Each pair of rows follows the source's 2px grid.
    private static Texture2D SeparateSleeves(Texture2D source)
    {
        Color[] pixels = new Color[Width * Height];
        source.GetData(pixels);
        Color[] layers = new Color[Width * 2 * Height];
        for (int y = 0; y < Height; y++)
            Array.Copy(pixels, y * Width, layers, y * Width * 2, Width);

        // Half-open horizontal spans of the two sleeves, starting just under the pauldrons.
        Split(84, [
            90,100, 90,102, 88,100, 88,100, 86,100, 86,100, 84,100, 82,98,
            82,96, 80,94, 80,94, 78,92, 76,92, 72,90, 72,90, 70,88,
            64,86, 64,82, 62,80, 62,78, 58,78, 58,76, 52,76, 50,72,
            52,72, 52,70, 48,70, 46,70, 44,68, 42,68, 42,56, 42,56,
            42,54, 44,54, 46,48, 48,50
        ], false);
        Split(84, [
            178,186, 178,186, 172,188, 170,188, 174,188, 168,186, 140,186,
            142,184, 144,182, 144,180, 146,180, 146,180, 148,182, 150,180,
            154,178, 158,176, 164,172
        ], true);
        Split(86, [142,152, 140,152, 140,154, 138,154, 138,156], true);

        // Keep the sash and the two inside edges of the lining. Below row
        // 172 only the outer trains are sampled, so neither old boot survives.
        ReadOnlySpan<byte> inseam = [
            106,134, 104,134, 102,136, 102,138, 100,138, 102,138, 102,138,
            104,138, 104,138, 106,138, 108,138, 108,138, 108,136, 106,136,
            104,136, 102,136, 102,134, 102,134, 100,134, 98,134, 96,134
        ];
        for (int dy = 0; dy < inseam.Length; dy++)
        {
            int left = inseam[dy & ~1], right = inseam[dy | 1];
            Array.Clear(layers, (130 + dy) * Width * 2 + left, right - left);
        }
        var atlas = new Texture2D(source.GraphicsDevice, Width * 2, Height);
        atlas.SetData(layers);
        return atlas;

        void Split(int top, ReadOnlySpan<byte> spans, bool far)
        {
            for (int dy = 0; dy < spans.Length; dy++)
            {
                int y = top + dy;
                int left = spans[dy & ~1], right = spans[dy | 1];
                int row = y * Width * 2;
                // Pick up one fold on either side of the sleeve, without tiling the
                // high-contrast gold cuff or leaving holes where the hand was.
                Color fold = pixels[y * Width + left - 2];
                Color lining = pixels[y * Width + right];
                Color shadow = pixels[106 * Width + 104];
                static bool SilkRed(Color c) => c.A == 255 && c.R > c.B && c.G < c.B;
                if (!SilkRed(fold)) fold = shadow;
                if (far || !SilkRed(lining)) lining = shadow;
                for (int x = left; x < right; ++x)
                {
                    layers[row + Width + x] = layers[row + x];
                    float mix = Math.Min(1, ((x - left) & ~1) / 6f);
                    // Both lining panels use the same cut. The left sleeve
                    // has already been removed, so mirror its clean backing
                    // under the original raised palm without borrowing a cuff.
                    layers[row + x] = far ? layers[row + Width - x - 1] : Color.Lerp(fold, lining, mix);
                }
            }
        }
    }

    private static float Ramp(float t, int start, int end) =>
        MathHelper.SmoothStep(0, 1, MathHelper.Clamp((t - start) / (end - start), 0, 1));

    // The portrait and the fading echo share one still pose. Keep the original
    // sleeves on the outer panels and reuse the cleared lining between them.
    private static void DrawHover(SpriteBatch batch, Vector2 center, Texture2D source, Color tint, float scale)
    {
        if (source.Width != Width || source.Height != Height)
        {
            batch.Draw(source, center, null, tint, 0, source.Size() / 2, scale, SpriteEffects.None, 0);
            return;
        }
        costume ??= SeparateSleeves(source);
        void Panel(Texture2D sheet, Rectangle rect) =>
            batch.Draw(sheet, center, rect, tint, 0, Waist - rect.TopLeft(), scale, SpriteEffects.None, 0);
        static Leg Rest(int side) => Step(side, Vector2.Zero, 0, 0, 0, 0, 0, null, 1);

        Panel(source, new Rectangle(0, 130, 98, 104));
        Panel(source, new Rectangle(136, 130, 104, 104));
        Panel(costume, new Rectangle(98, 130, 38, 42));
        DrawLeg(batch, center, Rest(-1), new Color(tint.ToVector4() * FarTint.ToVector4()), scale);
        DrawLeg(batch, center, Rest(1), tint, scale);
        Panel(source, new Rectangle(0, 0, Width, 130));
    }

    private static void DrawCostume(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 center, Texture2D source, float fade)
    {
        bool armed = boss.HasAim;
        Vector2 aim = armed ? boss.CueDirection : Vector2.UnitY;
        int frame = armed ? boss.Pattern.DashFrame : -1;
        if (source.Width != Width || source.Height != Height)
        {
            DrawDashMotion(boss, batch, center, aim, frame);
            batch.Draw(source, center, null, Color.White * fade, 0, source.Size() / 2, 1, SpriteEffects.None, 0);
            return;
        }
        costume ??= SeparateSleeves(source);
        Motion motion = Poses.GetOrCreateValue(boss);
        motion.Sample(boss, aim, frame);
        Pose pose = motion.Now;
        float bank = pose.Lean;
        float hips = bank + pose.Hips;
        float shoulders = bank + pose.ShoulderTurn;
        Vector2 waist = center + pose.Chest;
        Vector2 collar = waist + (Collar - Waist).RotatedBy(bank);
        Span<SnappedEnd> ends = stackalloc SnappedEnd[4];
        int snapped = DrawStrings(boss, batch, center, collar, shoulders, pose, fade, ends);
        DrawDashMotion(boss, batch, center, aim, frame);

        void Part(Rectangle rect, Vector2 anchor, Vector2 point, float angle, bool layer = false,
            bool flip = false, float scale = 1)
        {
            Vector2 origin = anchor - rect.TopLeft();
            if (flip) origin.X = rect.Width - origin.X;
            if (layer) rect.X += Width;
            batch.Draw(costume, point, rect, Color.White * fade, angle, origin, scale,
                flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }

        // Use the same teleport-safe history as the blades for the lined hem.
        Pose near = motion.Count > 0 ? motion.Past[0] : pose;
        Pose far = motion.Count > 0 ? motion.Past[motion.Count - 1] : pose;
        float turnLag = Math.Clamp(hips - far.Lean - far.Hips, -.75f, .75f);
        bool cancelled = boss.EchoTime > 0 || (frame is >= 60 and < 78 && boss.DashTime == 0);
        float stream = cancelled ? 0 : Hold(frame, 59, 72, 78, 94);
        float wave = boss.Tick * .079f;

        void Train(int x, int width, float phase, float drag)
        {
            // The two panels narrow independently during a dive. Keep the
            // upper edge attached and bend each two-pixel row only along X.
            for (int y = 172; y < 234; y += 2)
            {
                float u = (y - 172) / 60f;
                float shift = u * (drag * u + 10 * MathF.Sin(phase - 2.1f * u));
                Vector2 scale = new(1 - .35f * stream * u, 1);
                batch.Draw(costume, waist, new Rectangle(x, y, width, 2), Color.White * fade, hips,
                    new Vector2(Waist.X - x - shift / scale.X, Waist.Y - y), scale, SpriteEffects.None, 0);
            }
        }
        Train(0, 98, wave, 35 * near.Skirt + 26 * turnLag);
        Train(136, 104, wave - 1.3f, 38 * far.Skirt + 32 * turnLag);

        // The lining passes behind the knees. The sash covers both hip joints.
        Part(new Rectangle(0, 130, Width, 42), Waist, waist, hips);
        DrawLeg(batch, center, pose.FarLeg, FarTint * fade);
        DrawLeg(batch, center, pose.NearLeg, Color.White * fade);
        Part(new Rectangle(0, 98, Width, 32), Waist, waist, hips);
        Part(new Rectangle(72, 82, 96, 38), Waist, waist, bank);

        // Both hands use the long gripping sleeve. The old rear sleeve was an
        // open palm and only half as long, so it could not reach the second eye.
        void Arm(int side, Blade edge, bool forearm)
        {
            bool mirror = side > 0;
            Vector2 anchor = center + edge.Socket;
            Vector2 elbow = center + edge.Joint;
            Vector2 hand = center + edge.Glove(side);
            Vector2 Limb(Vector2 v) => mirror ? new Vector2(-v.X, v.Y) : v;
            if (forearm)
            {
                Vector2 fore = hand - elbow;
                float turn = fore.ToRotation() - Limb(Grip - Elbow).ToRotation();
                // Keep the glove at the ring. Fold spare sleeve behind the
                // cuff instead of scaling the fingers down with a bent arm.
                int fold = 2 * Math.Clamp((int)((36 - fore.Length()) * .5f), 0, 10);
                Part(new Rectangle(40, 104 + fold, 60, 54 - fold), Grip, hand, turn, true, mirror, .9f);
            }
            else
            {
                Vector2 upper = elbow - anchor;
                float turn = upper.ToRotation() - Limb(Elbow - Shoulder).ToRotation();
                float scale = Math.Clamp(upper.Length() / (Elbow - Shoulder).Length(), .86f, 1.23f);
                Part(new Rectangle(66, 84, 40, 28), Shoulder, anchor, turn, true, mirror, scale);
            }
        }
        Arm(1, pose.Right, false);
        Arm(-1, pose.Left, false);
        Part(new Rectangle(72, 66, 96, 20), Collar, collar, shoulders);
        Vector2 neck = new(120, 68);
        Vector2 nape = collar + (neck - Collar + Vector2.UnitY * (2 * pose.Nod)).RotatedBy(shoulders);
        Part(new Rectangle(88, 34, 64, 34), neck, nape, bank + pose.Gaze);
        if (boss.Phase is Act.Curtain or Act.Shatter)
            DrawCrackle(boss, batch, nape, bank + pose.Gaze, fade);
        if (pose.Steel > 0) DrawPair(boss, batch, center, motion, fade * pose.Steel);
        Arm(1, pose.Right, true);
        Arm(-1, pose.Left, true);
        DrawSnareGlint(boss, batch, center, pose, fade);
        DrawSnaps(batch, ends[..snapped], fade);
    }

    private static void DrawPair(CrimsonSeamTailor boss, SpriteBatch batch, Vector2 center, Motion motion, float opacity)
    {
        Pose pose = motion.Now;
        Blade left = pose.Left, right = pose.Right;
        Color cyan = new(94, 223, 255, 0);
        Color gold = new(255, 184, 68, 0);
        void Metal(Texture2D sprite, Blade edge, Color tint) =>
            batch.Draw(sprite, center + edge.Pin, null, tint * opacity, edge.Angle - Tilt, Rivet, BladeScale, SpriteEffects.None, 0);

        void Trace(bool upper, Texture2D sprite, Color tint)
        {
            if (motion.Count == 0) return;
            Blade edge = upper ? left : right;
            Blade prior = upper ? motion.Past[0].Left : motion.Past[0].Right;
            float speed = Ramp(Vector2.Distance(edge.Tip, prior.Tip), 10, 66);
            if (speed <= 0) return;
            // Sample rotation AND moving hinge, including each real wrist position
            // from before the catch. No straight trail projecting past a blade tip.
            Blade from = edge;
            // Cap the arc as well as its age so a skipped frame or a fast
            // reversal cannot leave a full wheel around the player.
            float swept = 0;
            for (int i = 0; i < motion.Count; i++)
            {
                Blade to = upper ? motion.Past[i].Left : motion.Past[i].Right;
                float turn = MathHelper.WrapAngle(to.Angle - from.Angle);
                if (Math.Abs(turn) > 1.45f || swept >= 1) break;
                float arc = Math.Abs(turn) / 1.85f;
                float light = speed * (1 - Math.Max(i * .25f, swept));
                if (i < 2) Metal(sprite, to, Color.White * (.135f * light));
                Blade newer = i < 2 ? edge : (upper ? motion.Past[i - 2].Left : motion.Past[i - 2].Right);
                Blade older = i + 1 < motion.Count ? (upper ? motion.Past[i + 1].Left : motion.Past[i + 1].Right) : to;
                Vector2 a = center + from.Tip;
                float before = MathHelper.WrapAngle(newer.Angle - from.Angle);
                float after = turn + MathHelper.WrapAngle(older.Angle - to.Angle);
                int steps = Math.Clamp((int)(Vector2.Distance(from.Tip, to.Tip) / 14f), 3, 12);
                for (int j = 1; j <= steps; ++j)
                {
                    float t = j / (float)steps;
                    Blade past = new(Vector2.CatmullRom(newer.Pin, from.Pin, to.Pin, older.Pin, t),
                        from.Angle + MathHelper.CatmullRom(before, 0, turn, after, t));
                    Vector2 b = center + past.Tip;
                    Vector2 span = a - b;
                    float weight = speed * (1 - Math.Max((i + t) * .25f, swept + t * arc));
                    if (weight <= 0) break;
                    batch.Draw(silkBeam.Value, (a + b) * .5f, new Rectangle(112, 0, 32, 64),
                        tint * (.76f * weight * opacity), span.ToRotation(), new Vector2(16, 32),
                        new Vector2((span.Length() + .035f) / 32, (1 + 3 * weight) / 16), SpriteEffects.None, 0);
                    a = b;
                }
                swept += arc;
                from = to;
            }
            Fleck(batch, center + edge.Tip, 8, 20, tint * (speed * opacity), edge.Angle + MathHelper.PiOver2);
        }

        // A wrist fighting its own tether is never a telegraph. Only the
        // fighting poses below can leave a cutting trail or an impact flare.
        if (!boss.Fighting || (boss.Phase == Act.Cross && boss.Tick < 0))
        {
            void Prop(int side, Texture2D sprite, Blade blade, Color tint)
            {
                if (boss.Phase == Act.Shatter)
                    blade = FallingBlade(side, blade, boss.Tick);
                if (boss.Phase == Act.Stitch && !boss.Open)
                {
                    // The hilt can pass the knot as she rises into position.
                    Vector2 grip = blade.Glove(side);
                    Vector2 span = blade.Tip - grip;
                    Vector2 knot = boss.Focus - boss.NPC.Center - grip;
                    float u = Math.Clamp(Vector2.Dot(knot, span) / span.LengthSquared(), 0, 1);
                    tint *= .24f + .76f * Ramp(Vector2.Distance(knot, span * u), 72, 118);
                }
                Metal(sprite, blade, tint);
                if (boss.Phase == Act.Cross)
                    DrawTremor(batch, center, blade, side, boss.Tick, opacity);
            }
            Prop(1, lowerBlade.Value, right, FarTint);
            Prop(-1, upperBlade.Value, left, Color.White);
            return;
        }

        Trace(false, lowerBlade.Value, cyan);
        Trace(true, upperBlade.Value, gold);
        Metal(lowerBlade.Value, right, Color.Lerp(new Color(150, 222, 255), Color.White, pose.Flash));
        Metal(upperBlade.Value, left, Color.White);

        static float Cross(Vector2 x, Vector2 y) => x.X * y.Y - y.X * x.Y;
        Vector2 a = left.Tip - left.Pin, b = right.Tip - right.Pin;
        Vector2 delta = right.Pin - left.Pin;
        float det = Cross(a, b);
        if (pose.Join == 0 && Math.Abs(det) > 1 && Cross(delta, a) / det is >= 0 and <= 1)
        {
            float u = Cross(delta, b) / det;
            if (u is >= 0 and <= 1)
                Fleck(batch, center + left.Pin + a * u, 18, 40, Ice * opacity, left.Angle);
        }
        // Light runs in from each tip while the hand draws back. Release
        // throws two short sparks along the actual jaw, never past its tip.
        if (pose.Charge > 0 && pose.Strike == 0)
        {
            void Glint(Blade blade)
            {
                Vector2 point = Vector2.Lerp(blade.Tip, blade.Pin, .79f * pose.Charge);
                Flare(batch, center + point, 28 + 35 * pose.Charge, Ice * (pose.Charge * opacity), blade.Angle);
            }
            Glint(left);
            Glint(right);
        }
        if (pose.Flash > 0)
            Flare(batch, center + left.Pin, 75, Ice * (pose.Flash * opacity), left.Angle);
        if (pose.Strike > 0 || pose.Shot != 0)
        {
            float impact = Math.Max(pose.Strike, Math.Abs(pose.Shot));
            Color warm = new Color(255, 151, 63, 0) * (impact * opacity);
            Blade active = pose.Shot > 0 ? right : left;
            Flare(batch, center + active.Pin, 96 + 27 * impact, warm, active.Angle);
            if (ModVfxAssets.TryGet(ModVfxAssets.MeteorStreak, out Texture2D streak))
            {
                void Spark(Blade blade)
                {
                    Vector2 head = Vector2.Lerp(blade.Pin, blade.Tip, 1 - .55f * impact);
                    batch.Draw(streak, center + head, null, warm, blade.Angle, new Vector2(streak.Width, streak.Height / 2f),
                        new Vector2(87, 26) / streak.Size(), SpriteEffects.None, 0);
                }
                if (pose.Shot <= 0) Spark(left);
                if (pose.Shot >= 0) Spark(right);
            }
        }
    }
}
