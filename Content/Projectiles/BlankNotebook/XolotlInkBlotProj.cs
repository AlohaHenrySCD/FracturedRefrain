using System;
using FracturedRefrain.Common.BlankNotebook;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.BlankNotebook;

public sealed class XolotlInkBlotProj : NotebookShot
{
    protected override int Windup => 40;
    protected override int Lifetime => 133;
    protected override void Step()
    {
        float t = Math.Min(Age / 40f, 1);
        Projectile.Center = Start + Aim * t - Vector2.UnitY * (570 * t * (1 - t));
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Vector2.Distance(targetHitbox.Center.ToVector2(), Projectile.Center) < 97;

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        target.AddBuff(BuffID.Darkness, 105);
        target.AddBuff(BuffID.Slow, 36);
    }

    protected override void Draw()
    {
        if (!Live)
            Pencil.Ring(Start + Aim, 90, Pencil.Draft, dotted: true);
        Sprite(Age * .015f, Live ? 1.5f : .32f, .86f);
    }
}
