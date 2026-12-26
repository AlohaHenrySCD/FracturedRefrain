using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FracturedRefrain.Common.CursedForest;

// Every sprite has its own pivot at the centre of a 128 px cell. The clavicle
// follows the pull first. The wrists, hem and mask are free to swing behind it.
[Autoload(Side = ModSide.Client)]
public sealed class ForestPuppet : ModSystem
{
    internal enum Sprite { Palm, Joint, Claw, Wrist, Gate, Roots, Leaf, Shard }
    private static Asset<Texture2D> parts, thicket, ribs;
    public override void Load()
    {
        parts = ModContent.Request<Texture2D>(HangingMan.Art + "HangingMan_Parts");
        thicket = ModContent.Request<Texture2D>(HangingMan.Art + "HangingMan_Thicket");
        ribs = ModContent.Request<Texture2D>(HangingMan.Art + "HangingMan_Heartwood");
    }
    public override void Unload() => parts = thicket = ribs = null;

    public override void PostUpdateNPCs()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || !ForestWorld.Fighting)
            return;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is HangingMan boss)
                boss.AnimateClient();
    }

    internal static void Branch(SpriteBatch batch, Sprite part, Vector2 at, float angle, Vector2 scale,
        Color tint, int facing = 1)
    {
        int index = (int)part;
        Rectangle cell = new(index % 4 * 128, index / 4 * 128, 128, 128);
        Vector2 origin = part is Sprite.Joint or Sprite.Claw ? new(64, 110) : new(64);
        batch.Draw(thicket.Value, at, cell, tint, angle, origin, scale,
            facing > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0);
    }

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

    internal static void Breastplate(SpriteBatch batch, Vector2 center, float open)
    {
        if (open > 0)
            Piece(batch, 12, center + Vector2.UnitY * 4, 0, new Vector2(1.2f),
                new Color(255, 178, 62, 0) * open);
        for (int side = -1; side <= 1; side += 2)
            batch.Draw(ribs.Value, center + new Vector2(side * (1 + 14 * open), 27),
                null, Color.White, (.92f * open - .14f) * side, new Vector2(side < 0 ? 66 : 14, 72),
                .9f, side < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
    }

    internal static Vector2 Draw(SpriteBatch batch, Vector2 center, int facing, float scale, float lag,
        float slump, float grasp, float reach, float dissolve, float flash, float thorn,
        int phase = 0, Vector2 leadArm = default, Vector2 otherArm = default, float opacity = 1, float kneel = 0)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float sway = MathF.Sin(3.4f * time);
        float lean = lag * facing / 17;
        float twist = -.26f * lean + .04f * sway + kneel * .64f;
        // Fold the knees around planted boots, then pivot the torso at the hip.
        // The pelvis sinks independently of the NPC's combat hitbox.
        float fold = kneel * 1.31f;
        // As the shin hinges back the toe, 10 px ahead of the ankle, becomes the contact point.
        float sink = 37 * (1 - MathF.Cos(fold)) - 10 * MathF.Sin(fold);
        Vector2 hip = center + Vector2.UnitY * ((20 + sink) * scale);
        Vector2 At(float x, float y) => hip + new Vector2(facing * x, y - 20).RotatedBy(facing * .64f * kneel) * scale;
        center = At(0, 0);
        Color cloth = Color.Lerp(Color.White, new Color(255, 210, 135), flash) * ((1 - dissolve) * opacity);
        void Limb(int index, Vector2 pos, float angle, int sign = 1) =>
            Piece(batch, index, pos, facing * angle, new Vector2(scale), cloth, sign * facing);

        // Alpha zero adds light with Terraria's premultiplied sprite batch.
        Color light = (phase == 3 ? new Color(255, 58, 30, 0) : new Color(255, 154, 57, 0)) * (thorn * opacity);
        if (thorn > 0)
        {
            Piece(batch, 12, At(0, -23), 0, new Vector2(scale * (2.1f + flash)),
                light * (.54f + .09f * sway + flash));
            Piece(batch, 8, At(0, -23), time * .32f, new Vector2(scale * (1.04f + .04f * sway)),
                Color.White * thorn * (1 - dissolve) * opacity);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            float flutter = MathF.Sin(time * 3.1f + side);
            if (thorn > 0)
                Piece(batch, 7, At(8 * side, -18), facing * (.12f * flutter - side * .35f * grasp),
                    new Vector2(scale * (.68f + .59f * thorn)), Color.White * Math.Min(1, thorn * 2) * (1 - dissolve) * opacity, facing * side);
            if (kneel <= 0)
                Limb(5, At(side * 9, 20), -.08f * side - lean * .58f + .07f * slump * flutter, side);
            else
            {
                float angle = -fold * facing;
                Vector2 thigh = hip + new Vector2(9 * facing * side * scale, 0);
                Vector2 knee = thigh + Vector2.UnitY.RotatedBy(angle) * (19 * scale);
                SpriteEffects flip = side * facing > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
                batch.Draw(parts.Value, thigh, new Rectangle(128, 188, 128, 25), cloth, angle,
                    new Vector2(64, 4), scale, flip, 0);
                batch.Draw(parts.Value, knee, new Rectangle(128, 209, 128, 47), cloth, -angle,
                    new Vector2(64, 2), scale, flip, 0);
            }
            float sash = side * (-.21f + .18f * flutter) - lean * .96f;
            Limb(6, At(side * 14, -13), MathHelper.Lerp(sash, side > 0 ? 1.18f : .52f, kneel), side);
        }
        if (kneel <= 0)
            Limb(0, center, twist);
        else
        {
            // The collar holds its shape. Below the belt the coat gathers over the folded legs.
            SpriteEffects flip = facing > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
            batch.Draw(parts.Value, center, new Rectangle(0, 0, 128, 64), cloth, facing * twist,
                new Vector2(64), scale, flip, 0);
            batch.Draw(parts.Value, center, new Rectangle(0, 64, 128, 64), cloth, facing * twist,
                new Vector2(64, 0), new Vector2(1, 1 - .40f * kneel * kneel) * scale, flip, 0);
        }
        Vector2 hand = default;
        for (int side = -1; side <= 1; side += 2)
        {
            bool front = side > 0;
            float raise = front ? reach : grasp;
            Vector2 pose = front ? leadArm : otherArm;
            float shoulder = -.21f * side - .27f * lean + .05f * sway - side * (raise * 1.04f + pose.X);
            float wrist = -.06f * side - .66f * lean + .08f * MathF.Sin(time * 4 + side)
                - side * (raise * (front ? 1.85f : 3.45f) + pose.Y);
            Vector2 arm = At(side * 24, -18);
            if (kneel > 0)
            {
                shoulder = MathHelper.Lerp(shoulder, front ? -1.33f : .85f, kneel);
                wrist = MathHelper.Lerp(wrist, front ? -.7f : -.24f, kneel);
            }
            Vector2 elbow = arm + (Vector2.UnitY * (22 * scale)).RotatedBy(shoulder * facing);
            Limb(3, arm, shoulder, side);
            Limb(4, elbow, wrist, side);
            if (front || pose != Vector2.Zero)
            {
                Vector2 palm = elbow + (Vector2.UnitY * (33 * scale)).RotatedBy(wrist * facing);
                if (front)
                    hand = palm;
                if (pose != Vector2.Zero)
                    Piece(batch, 12, palm, 0, new Vector2(.6f), light * Math.Min(1, pose.Length()));
            }
        }

        Vector2 neck = At(lean * 9, -24 + slump * 6 + sway * 1.4f);
        float nod = twist + .12f * slump - .28f * reach + .31f * kneel;
        Limb(2, neck, nod);
        // The mask is the only piece that survives the last fall.
        Vector2 mask = neck + new Vector2(facing * 16, 82) * (dissolve * scale);
        float tilt = facing * (nod + 1.15f * dissolve);
        Piece(batch, phase == 3 ? 14 : 1, mask, tilt, new Vector2(scale), Color.White * opacity, facing);
        if (phase > 0 && thorn > 0)
        {
            Piece(batch, 15, mask, tilt, new Vector2(scale), Color.White * thorn * opacity, facing);
            Vector2 eye = mask + (new Vector2(facing * 8, -15) * scale).RotatedBy(tilt);
            float glint = .12f + .06f * sway + .24f * flash + (phase == 3 ? .14f : 0);
            Piece(batch, 13, eye, tilt + MathHelper.PiOver2, new Vector2(.25f, glint), light);
        }
        return hand;
    }
}
