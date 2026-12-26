using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FracturedRefrain.Common.CursedForest;

// Both the NPC in the hollow and the suspended figure use this mask and torn mantle.
// Coordinates are in screen pixels relative to the middle of the hanging body.
internal static class ForestPuppet
{
    internal static void DrawStanding(SpriteBatch batch, Vector2 feet, int facing) =>
        Draw(batch, feet - Vector2.UnitY * 27, facing, .6f, 0, 0, 0, 0, 0);

    internal static void Draw(SpriteBatch batch, Vector2 center, int facing, float scale, float lag,
        float slump, float grasp, float reach, float dissolve, float flash = 0)
    {
        Color ink = new(26, 15, 33), shade = new(55, 35, 61), fold = new(109, 67, 83);
        Color rust = new(181, 58, 39), gold = new(255, 162, 71), linen = new(255, 239, 193);
        float opacity = 1 - dissolve;
        float lean = lag * facing;
        Vector2 At(float x, float y) => center + new Vector2(facing * x, y) * scale;
        void Stroke(float x, float y, float u, float v, float w, Color c) =>
            ForestInk.Line(batch, At(x, y), At(u, v), w * scale, Color.Lerp(c, gold, flash) * opacity);

        // The chest is held at the knot. Boots, hem, wrists and head trail behind it.
        for (int side = -1; side <= 1; side += 2)
        {
            float foot = 7 * side + lean;
            Stroke(5 * side, 9, foot, 42, 11, ink);
            Stroke(5 * side, 12, foot, 36, 6, fold);
            Stroke(foot - 4, 41, foot + 7, 41, 8, ink);
            Stroke(foot - 3, 39, foot + 6, 39, 2, rust);
        }
        for (int i = -2; i <= 2; i++)
        {
            float tail = 9 * i + lean * .9f;
            float hem = i % 2 == 0 ? 19 : 27;
            Stroke(i * 4, -14, tail, hem, 13, ink);
            Stroke(i * 4, -14, tail, hem - 3, 8, i == 0 ? fold : shade);
            Stroke(i * 4, -14, tail, hem - 3, 2, i == 0 ? gold : fold);
        }
        Stroke(-12, 3, 12, 3, 6, ink);
        Stroke(-9, 3, 8, 3, 2, rust);
        for (int side = -1; side <= 1; side += 2)
        {
            bool free = side == 1;
            float elbow = side * 20 + lean * .4f + (free ? reach * 9 : -grasp * 9);
            float bend = 3 - (free ? reach * 10 : grasp * 14);
            float hand = side * 21 + lean + (free ? reach * 25 : grasp * 8);
            float wrist = 20 - (free ? reach * 35 : grasp * 46);
            Stroke(12 * side, -15, elbow, bend, 12, ink);
            Stroke(elbow, bend - 2, hand, wrist, 10, ink);
            Stroke(12 * side, -15, elbow, bend, 7, fold);
            Stroke(elbow, bend, hand, wrist, 6, shade);
            Stroke(hand - 3, wrist, hand + 3, wrist, 7, linen);
            Stroke(hand - 3, wrist - 4, hand + 3, wrist - 4, 3, rust);
        }
        Stroke(-19, -14, 19, -14, 13, ink);
        Stroke(-17, -14, 2, -8, 7, rust);
        Stroke(2, -8, 17, -15, 7, rust);
        Stroke(-16, -11, 2, -5, 2, gold);
        Stroke(2, -5, 16, -12, 2, gold);
        Stroke(0, -9, 0, -3, 5, linen);

        // A bone mask with one hairline crack and two ember-coloured tears.
        float x = 2 + lean * .55f;
        float y = -29 + 8 * slump + 61 * dissolve;
        void Mask(float a, float b, float c, float d, float width, Color color) =>
            ForestInk.Line(batch, At(x + a, y + b), At(x + c, y + d), width * scale, color);
        Mask(-16, -1, 15, -1, 26, ink);
        Mask(-11, -4, 10, -4, 26, ink);
        Mask(-14, -3, 13, -3, 19, fold);
        Mask(-10, -12, 10, -12, 3, rust);
        Mask(-11, -3, 12, -3, 16, linen);
        Mask(-8, 5, 9, 5, 9, linen);
        Mask(-4, 10, 5, 10, 4, linen);
        Mask(-9, -3, -3, -1, 6, ink);
        Mask(4, -1, 10, -3, 6, ink);
        Mask(-7, 1, -6, 7, 2, rust);
        Mask(8, 1, 6, 7, 2, rust);
        Mask(-7, -2, -5, -2, 2, gold);
        Mask(6, -2, 8, -2, 2, gold);
        Mask(3, -11, 0, -7, 2, shade);
        Mask(0, -7, 3, -5, 2, shade);
        Mask(-1, 6, 2, 6, 2, shade);
    }
}
