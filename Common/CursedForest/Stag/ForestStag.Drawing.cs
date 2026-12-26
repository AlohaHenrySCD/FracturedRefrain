using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

public sealed partial class ForestStag
{
    // Art coordinates below are two-pixel cells measured from the hooves.
    // Flipping the whole skeleton keeps the lantern cords pointing down.
    private readonly struct Rig(SpriteBatch batch, Texture2D parts, Vector2 root, int facing, float scale)
    {
        internal Vector2 At(Vector2 point) => root + point * new Vector2(facing * 2, 2) * scale;
        internal void Part(int x, int y, int width, int height, Vector2 pivot, Vector2 point,
            float angle, Color tint, float stretch = 1, Texture2D sheet = null)
        {
            if (facing < 0)
                pivot.X = width - pivot.X;
            batch.Draw(sheet ?? parts, At(point), new Rectangle(x * 2, y * 2, width * 2, height * 2),
                tint, angle * facing, pivot * 2, new Vector2(scale, stretch * scale),
                facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        }

        internal void Leg(Vector2 hip, float gait, float stride, float fold, bool fore, bool far, Color tint, float lift)
        {
            float swing = MathF.Sin(gait);
            Vector2 hoof = new(hip.X + 17 * swing * stride + (fore ? 1 : -2) + (fore ? 14 : -13) * fold,
                (far ? -9 : -6) - 14 * Math.Max(0, MathF.Cos(gait)) * stride - lift);
            // Two links meet at the knee. The hooves are planted while the
            // shoulders bob, then lift on the forward half of the stride.
            Vector2 axis = hoof - hip;
            Vector2 side = new Vector2(axis.Y, -axis.X).SafeNormalize(Vector2.UnitX);
            float bend = MathF.Sqrt(Math.Max(0, 21 * 21 - axis.LengthSquared() * .25f));
            Vector2 knee = hip + axis * .5f + side * (fore ? -bend : bend);
            Vector2 shin = hoof - knee, thigh = knee - hip;
            Part(72, 55, 16, 10, new(5, 2), hoof, stride * swing * .31f, tint);
            Part(52, 55, 18, 30, new(9, 4), knee, shin.ToRotation() - MathHelper.PiOver2, tint, shin.Length() / 21);
            Part(fore ? 26 : 0, 54, 24, 34, new(12, 6), hip, thigh.ToRotation() - MathHelper.PiOver2,
                tint, thigh.Length() / 21);
        }

        internal void Lantern(SpriteBatch sprite, Vector2 anchor, float swing, float length, Color tint)
        {
            Vector2 point = anchor + Vector2.UnitY.RotatedBy(swing) * length;
            ForestInk.Line(sprite, At(anchor), At(point), 3, new Color(44, 19, 42));
            ForestInk.Line(sprite, At(anchor), At(point), 1.4f, tint);
            Part(74, 66, 12, 20, new(6, 2), point, swing, tint);
        }
    }

    public override bool PreDraw(SpriteBatch batch, Vector2 screenPos, Color drawColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        bool dummy = NPC.IsABestiaryIconDummy;
        Vector2 feet = (dummy ? NPC.Center + Vector2.UnitY * 40 : NPC.Bottom) - screenPos;
        int direction = NPC.spriteDirection == -1 ? -1 : 1;
        Texture2D parts = ModContent.Request<Texture2D>(Art + "ForestStag_Parts").Value;
        Rig rig = new(batch, parts, feet, direction, dummy ? .29f : 1);
        float clock = Main.GlobalTimeWrappedHourly;
        float run = Math.Abs(Position(Age).X - Position(Age - 1).X);
        float stride = Math.Min(1, run / 5);
        float gait = Math.Abs(NPC.Bottom.X - start.X) / 37f;
        float breathe = MathF.Sin(clock * 2.8f);
        float fall = Move == Motion.Fall ? Ease(Age / 50f) : 0;
        float freed = Move == Motion.Release ? Ease((Age - Impact) / 24f) : Move == Motion.Rest ? 1 : 0;
        float rest = Move switch
        {
            Motion.Sleep => 1,
            Motion.Wake => 1 - Ease(Age / 85f),
            Motion.Rest or Motion.Release => freed * .76f,
            _ => fall
        };
        float wind = Charging || Jumping ? Ease(Age / (float)Warning) * (1 - Ease((Age - Warning) / 12f)) : 0;
        float leap = Jumping ? MathF.Sin(Math.Clamp((Age - Warning) / (float)Travel, 0, 1) * MathF.PI) : 0;
        float stamp = Move == Motion.Stomp ? Ease(Age % (80 - tempo * 7) / 42f) *
            (1 - Ease((Age % (80 - tempo * 7) - 38) / 11f)) : 0;
        float pitch = .043f * stride * MathF.Sin(gait) + wind * .11f - leap * .17f - stamp * .26f + fall * .18f;
        Vector2 center = new(-wind * 4, -46 + 10 * rest + 9 * fall + 5 * wind + breathe -
            3 * MathF.Cos(gait * 2) * stride - stamp * 6);
        Vector2 Body(float x, float y) => center + new Vector2(x, y).RotatedBy(pitch);

        Color tint = Color.Lerp(drawColor, Color.White, .78f);
        if (NPC.justHit)
            tint = Color.Lerp(tint, Color.LightPink, .65f);
        if (Move == Motion.Fall)
            tint *= 1 - Ease((Age - 72) / 45f);
        Color far = Color.Lerp(tint, new Color(68, 44, 75, tint.A), .53f) * (tint.A / 255f);
        rig.Leg(Body(-17, 3), gait, stride, rest, false, true, far, 7 * leap);
        rig.Leg(Body(17, 3), gait + 3, stride, rest, true, true, far, 19 * stamp + 13 * leap);
        rig.Part(94, 18, 27, 30, new(21, 7), Body(-41, -7), pitch + .14f * breathe + .44f * stride, tint);
        rig.Part(0, 0, 92, 46, new(46, 22), center, pitch, tint, sheet: TextureAssets.Npc[Type].Value);
        rig.Leg(Body(-27, 3), gait + 3.5f, stride, rest, false, false, tint, 11 * leap);
        rig.Leg(Body(28, 3), gait + .6f, stride, rest, true, false, tint, 23 * stamp + 16 * leap);
        rig.Part(111, 89, 92, 48, new(46, 22), center, pitch, tint);
        float deck = pitch * .61f;
        rig.Part(0, 99, 101, 80, new(56, 80), center, deck, tint);
        if (Move == Motion.Fall)
        {
            // The east, west and highest windows go dark in turn.
            if (Age >= 10) rig.Part(212, 97, 9, 8, new(-6, 31), center, deck, tint);
            if (Age >= 27) rig.Part(212, 97, 9, 8, new(27, 30), center, deck, tint);
            if (Age >= 44) rig.Part(212, 97, 9, 8, new(6, 43), center, deck, tint);
        }
        else if (freed == 1 && (Move == Motion.Release || clock % 8 < 4))
        {
            int wave = Math.Abs((int)(Main.GameUpdateCount / 9 % 4) - 2);
            rig.Part(205 + wave * 16, 114, 16, 16, new(7, 49), center, deck, tint);
        }

        float tilt = pitch + .48f * rest + .51f * wind + .24f * stride + .014f * breathe;
        Vector2 shoulder = Body(31, -5);
        rig.Part(0, 0, 42, 52, new(17, 39), shoulder, tilt, tint);
        Vector2 head = shoulder + new Vector2(13, -31).RotatedBy(tilt);
        float nod = tilt * .67f + .12f * rest;
        Vector2 Face(float x, float y) => head + new Vector2(x, y).RotatedBy(nod);
        rig.Part(121, 0, 128, 80, new(53, 80), head, nod, tint);
        rig.Part(44, 0, 48, 36, new(10, 11), head, nod, tint);
        rig.Part(95, 1, 25, 16, new(23, 13), Face(-1, -1), nod + .09f * MathF.Sin(clock * 4), tint);
        if (rest > .84f || clock % 4.5f < .11f)
            rig.Part(90, 64, 12, 8, Vector2.Zero, Face(3, 0), nod, tint);
        else if (freed > 0)
            rig.Part(74, 88, 11, 7, Vector2.Zero, Face(4, 1), nod, tint);
        float swing = stride * .67f + .17f * MathF.Sin(clock * 3.5f + gait * .1f);
        rig.Lantern(batch, Face(-25, -30), swing, 10, tint);
        rig.Lantern(batch, Face(46, -30), swing * .81f, 14, tint);

        if (freed < 1)
        {
            Color rope = tint * (1 - freed);
            if (Broken == 0)
                rig.Part(111, 140, 92, 50, new(46, 22), center, pitch, rope);
            if (Broken < 2)
                rig.Part(110, 193, 93, 46, new(46, 22), center, pitch, rope);
            rig.Part(0, 181, 93, 55, new(46, 22), center, pitch, rope);
        }
        if (!dummy)
            DrawSignals(batch, screenPos);
        return false;
    }
}
