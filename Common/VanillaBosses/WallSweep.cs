using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Common.VanillaBosses;

public sealed class WallSweep : WallShot
{
    protected override int SourceType => NPCID.WallofFleshEye;
    protected override int MasterDamage => BossRules.Sweep;
    protected override Color Tint => Color.Red;
    protected override int Warning => 36;
    protected override int Duration => 24;
    protected override Vector2 PositionAt(int tick) => Source.Center;

    // Both eyes use the same snapshot. Keep the focus in front if the Wall overtakes it.
    private Vector2 Focus
    {
        get
        {
            float ahead = (Origin.X - Source.Center.X) * Source.direction;
            return new Vector2(Source.Center.X + Source.direction * System.MathF.Max(128, ahead), Origin.Y);
        }
    }

    private Vector2 End(float progress)
    {
        Vector2 axis = (Focus - Source.Center).SafeNormalize(Vector2.UnitX);
        return Source.Center + axis.RotatedBy((progress - .5f) * .24f * Source.direction) * 1800;
    }

    private Vector2 Tip => End((Age - Warning - 1f) / (Duration - 1));
    internal Vector2 DrawStart => Source.Center;
    internal Vector2 DrawTip => Tip;
    internal Vector2 DrawFocus => Focus;
    internal Vector2 DrawEnd(float progress) => End(progress);
    internal const float Width = 14;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float distance = 0;
        return Valid && Live && Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Source.Center, Tip, Width, ref distance);
    }

    protected override void Draw()
    {
        if (!Live)
        {
            Line(Source.Center, End(0), 3, Tint);
            Line(Source.Center, End(.5f), 2, Color.Salmon);
            Line(Source.Center, End(1), 2, Tint * .8f);
            Ring(Focus, 12 + Warning - Age, 3, Tint);
            return;
        }
        Line(Source.Center, Tip, Width, Tint);
        Line(Source.Center, Tip, 5, Color.LightYellow);
    }
}
