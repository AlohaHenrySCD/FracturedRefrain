using System;
using System.IO;
using FracturedRefrain.Common.NPCs;
using FracturedRefrain.Common.VFX;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace FracturedRefrain.Content.Projectiles.UndyingWyrms;

public sealed class UndyingLinkBeam : WyrmHazard
{
    private const float Width = 18;
    private Vector2 span;
    private byte slot;
    private int Wait => (int)Projectile.ai[0];
    protected override int Duration => Wait + (int)Projectile.ai[1];
    protected override bool Stationary => true;
    protected override bool Dangerous => Age >= Wait;
    private Vector2 End => Projectile.Center + span.RotatedBy(Math.Max(0, Age - Wait) * Projectile.ai[2]);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void OnSpawn(IEntitySource source)
    {
        base.OnSpawn(source);
        span = Projectile.velocity;
        Projectile.velocity = Vector2.Zero;
        slot = source is EntitySource_Parent { Entity: NPC { ModNPC: UndyingWyrmBase d } } ? (byte)d.Slot : (byte)2;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        base.SendExtraAI(writer);
        writer.WriteVector2(span);
        writer.Write(slot);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        base.ReceiveExtraAI(reader);
        span = reader.ReadVector2();
        slot = reader.ReadByte();
    }

    internal bool Near(Vector2 point, float margin) =>
        WyrmArt.IntersectsLine(Utils.CenteredRectangle(point, Vector2.One * margin * 2), Projectile.Center, End, Width);

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        Dangerous && WyrmArt.IntersectsLine(targetHitbox, Projectile.Center, End, Width);

    public override void AI() => BeamSound(Wait, slot);

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.netMode == NetmodeID.Server)
            return false;
        Color tint = WyrmArt.Soul(slot);
        Vector2 a = Projectile.Center;
        WyrmStripDrawer.DrawBeam(a, End, tint, Width, Age / (float)Wait, !Dangerous);
        if (!Dangerous && Projectile.ai[2] != 0)
            WyrmArt.Dashes(Main.spriteBatch, a, a + span.RotatedBy(Projectile.ai[2] * 24), tint * .35f, 2);
        return false;
    }
}
