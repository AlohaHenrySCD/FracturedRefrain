using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// Every sprite has its own pivot at the centre of a 128 px cell. The clavicle
// follows the pull first. The wrists, hem and mask are free to swing behind it.
[Autoload(Side = ModSide.Client)]
public sealed class ForestPuppet : ModSystem
{
    private static Asset<Texture2D> parts;
    public override void Load() => parts = ModContent.Request<Texture2D>(
        "FracturedRefrain/Common/CursedForest/Battle/HangingMan_Parts");
    public override void Unload() => parts = null;

    internal static void Piece(SpriteBatch batch, int index, Vector2 pivot, float angle,
        Vector2 scale, Color tint, int facing = 1)
    {
        int trim = index == 9 ? 32 : 0;
        Rectangle cell = new(index % 4 * 128, index / 4 * 128 + trim, 128, 128 - 2 * trim);
        batch.Draw(parts.Value, pivot, cell, tint, angle, new Vector2(64, 64 - trim), scale,
            facing > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
    }

    internal static void Cable(SpriteBatch batch, Vector2 a, Vector2 b, float thickness, Color color)
    {
        Vector2 v = b - a;
        Piece(batch, 9, (a + b) * .5f, v.ToRotation(), new Vector2((v.Length() + 3) / 128, thickness), color);
    }

    internal static void DrawStanding(SpriteBatch batch, Vector2 feet, int facing) =>
        Draw(batch, feet - Vector2.UnitY * 26, facing, .45f, 0, 0, 0, 0, 0, 0,
            ForestWorld.Cursed ? .24f : 0);

    internal static void Draw(SpriteBatch batch, Vector2 center, int facing, float scale, float lag,
        float slump, float grasp, float reach, float dissolve, float flash, float thorn,
        int phase = 0, Vector2 leadArm = default, Vector2 otherArm = default)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float sway = MathF.Sin(3.4f * time);
        float lean = lag * facing / 17;
        float twist = -.26f * lean + .04f * sway;
        Vector2 At(float x, float y) => center + new Vector2(facing * x, y) * scale;
        Color cloth = Color.Lerp(Color.White, new Color(255, 210, 135), flash) * (1 - dissolve);
        void Limb(int index, Vector2 pos, float angle, int sign = 1) =>
            Piece(batch, index, pos, facing * angle, new Vector2(scale), cloth, sign * facing);

        // Alpha zero adds light with Terraria's premultiplied sprite batch.
        Color light = (phase == 3 ? new Color(255, 58, 30, 0) : new Color(255, 154, 57, 0)) * thorn;
        if (thorn > 0)
        {
            Piece(batch, 12, At(0, -23), 0, new Vector2(scale * (2.1f + flash)),
                light * (.54f + .09f * sway + flash));
            Piece(batch, 8, At(0, -23), time * .32f, new Vector2(scale * (1.04f + .04f * sway)),
                Color.White * thorn * (1 - dissolve));
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float flutter = MathF.Sin(time * 3.1f + side);
            if (thorn > 0)
                Piece(batch, 7, At(8 * side, -18), facing * (.12f * flutter - side * .35f * grasp),
                    new Vector2(scale * (.68f + .59f * thorn)), Color.White * Math.Min(1, thorn * 2) * (1 - dissolve), facing * side);
            Limb(5, At(side * 9, 20), -.08f * side - lean * .58f + .07f * slump * flutter, side);
            Limb(6, At(side * 14, -13), side * (-.21f + .18f * flutter) - lean * .96f, side);
        }
        Limb(0, center, twist);
        for (int side = -1; side <= 1; side += 2)
        {
            bool front = side > 0;
            float raise = front ? reach : grasp;
            Vector2 pose = front ? leadArm : otherArm;
            float shoulder = -.21f * side - .27f * lean + .05f * sway - side * (raise * 1.04f + pose.X);
            float wrist = -.06f * side - .66f * lean + .08f * MathF.Sin(time * 4 + side)
                - side * (raise * (front ? 1.85f : 3.45f) + pose.Y);
            Vector2 arm = At(side * 24, -18);
            Vector2 elbow = arm + (Vector2.UnitY * (22 * scale)).RotatedBy(shoulder * facing);
            Limb(3, arm, shoulder, side);
            Limb(4, elbow, wrist, side);
            if (pose != Vector2.Zero)
            {
                Vector2 palm = elbow + (Vector2.UnitY * (33 * scale)).RotatedBy(wrist * facing);
                Piece(batch, 12, palm, 0, new Vector2(.6f), light * Math.Min(1, pose.Length()));
            }
        }

        Vector2 neck = At(lean * 9, -24 + slump * 6 + sway * 1.4f);
        float nod = twist + .12f * slump - .28f * reach;
        Limb(2, neck, nod);
        // The mask is the only piece that survives the last fall.
        Vector2 mask = neck + new Vector2(facing * 16, 82) * (dissolve * scale);
        float tilt = facing * (nod + 1.15f * dissolve);
        Piece(batch, phase == 3 ? 14 : 1, mask, tilt, new Vector2(scale), Color.White, facing);
        if (phase > 0 && thorn > 0)
        {
            Piece(batch, 15, mask, tilt, new Vector2(scale), Color.White * thorn, facing);
            Vector2 eye = mask + (new Vector2(facing * 8, -15) * scale).RotatedBy(tilt);
            float glint = .12f + .06f * sway + .24f * flash + (phase == 3 ? .14f : 0);
            Piece(batch, 13, eye, tilt + MathHelper.PiOver2, new Vector2(.25f, glint), light);
        }
    }
}
