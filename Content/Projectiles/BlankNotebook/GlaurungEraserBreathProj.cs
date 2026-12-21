using FracturedRefrain.Common.BlankNotebook;
using FracturedRefrain.Content.Buffs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class GlaurungEraserBreathProj : NotebookShot
{
    protected override int Lifetime => 104;
    protected override int Windup => 45;
    private Vector2 End => Start + Aim * 2300;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Pencil.Touches(targetHitbox, Start, End, 118);

    public override void OnHitPlayer(Player target, Player.HurtInfo info) =>
        target.AddBuff(ModContent.BuffType<FadedDraftBuff>(), 240);

    protected override void Draw()
    {
        Vector2 edge = new Vector2(-Aim.Y, Aim.X) * 59;
        if (!Live)
        {
            Pencil.Dash(Start + edge, End + edge);
            Pencil.Dash(Start - edge, End - edge);
            return;
        }
        Pencil.Line(Start, End, Pencil.Lead, 123);
        Pencil.Line(Start, End, Pencil.Paper, 118);
        for (int i = Age * 13 % 132; i < 2300; i += 132)
            Main.EntitySpriteDraw(Art, Start + Aim * i - Main.screenPosition, null, Color.White,
                Aim.ToRotation(), Art.Size() / 2, 1, Microsoft.Xna.Framework.Graphics.SpriteEffects.None);
    }
}
